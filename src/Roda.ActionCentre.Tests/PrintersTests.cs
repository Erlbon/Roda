using System;
using System.Collections.Generic;
using System.Linq;
using System.Printing;
using System.Threading;
using System.Threading.Tasks;
using Roda.ActionCentre.Printers;
using Roda.Common.Localization;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>4277A: the Printers window's logic, against made-up printers and documents. No test here touches a real printer.</summary>
    public class PrintersTests
    {
        private const string Office = "Office printer", Kitchen = "Kitchen printer";

        private static PrintedDocument Letter(PrintJobStatus status = PrintJobStatus.Printing, int printed = 1) => new PrintedDocument(12, "Letter.pdf", 9, printed, status);
        private static PrintedDocument Tickets(PrintJobStatus status = PrintJobStatus.Spooling) => new PrintedDocument(7, "Tickets.pdf", 2, 0, status);

        private sealed class FakePrinter
        {
            public PrintQueueStatus Status;
            public List<PrintedDocument> Documents = new List<PrintedDocument>();
        }

        /// <summary>Printers that keep what they are told, and write down every call so a test can see where it went.</summary>
        private sealed class FakePrintSystem : IPrintSystem
        {
            private readonly object _lock = new object();
            public readonly Dictionary<string, FakePrinter> Printers = new Dictionary<string, FakePrinter>();
            public readonly List<string> Calls = new List<string>();
            public string Default;
            public PrintServiceException ListFails;
            public PrintServiceException ActionsFail;
            /// <summary>The first read of <see cref="SlowPrinter"/> answers with what was true when it was asked, but only once this opens.</summary>
            public ManualResetEventSlim Gate;
            public string SlowPrinter;
            private int _slowReads;

            public PrinterList ListPrinters()
            {
                lock (_lock)
                {
                    if (ListFails != null) throw ListFails;
                    return new PrinterList(Printers.Keys.ToList(), Default, true);
                }
            }

            public PrinterState ReadPrinter(string printer)
            {
                PrinterState answer;
                lock (_lock) answer = new PrinterState(Printers[printer].Status, Printers[printer].Documents.ToList());
                if (printer == SlowPrinter && Gate != null && Interlocked.Increment(ref _slowReads) == 1) Assert.True(Gate.Wait(TimeSpan.FromSeconds(30)));
                return answer;
            }

            public void SetDefault(string printer) => Act("default", printer, null, () => Default = printer);

            public void SetPaused(string printer, bool paused) => Act(paused ? "pause" : "resume", printer, null,
                () => Printers[printer].Status = paused ? Printers[printer].Status | PrintQueueStatus.Paused : Printers[printer].Status & ~PrintQueueStatus.Paused);

            public void SetDocumentPaused(string printer, int document, bool paused) => Act(paused ? "pause" : "resume", printer, document,
                () => Replace(printer, document, d => d with { Status = paused ? d.Status | PrintJobStatus.Paused : d.Status & ~PrintJobStatus.Paused }));

            public void CancelDocument(string printer, int document) => Act("cancel", printer, document,
                () => Printers[printer].Documents.RemoveAll(d => d.Id == document));

            private void Replace(string printer, int document, Func<PrintedDocument, PrintedDocument> change)
            {
                List<PrintedDocument> documents = Printers[printer].Documents;
                int at = documents.FindIndex(d => d.Id == document);
                documents[at] = change(documents[at]);
            }

            private void Act(string what, string printer, int? document, Action effect)
            {
                lock (_lock)
                {
                    Calls.Add(document == null ? $"{what}|{printer}" : $"{what}|{printer}|{document}");
                    if (ActionsFail != null) throw ActionsFail;
                    effect();
                }
            }
        }

        private static FakePrintSystem Offices()
        {
            var system = new FakePrintSystem { Default = Office };
            system.Printers[Office] = new FakePrinter { Documents = { Letter(), Tickets() } };
            system.Printers[Kitchen] = new FakePrinter { Status = PrintQueueStatus.PaperOut };
            return system;
        }

        private static async Task WaitFor(Func<bool> condition)
        {
            for (int i = 0; i < 1000 && !condition(); i++) await Task.Delay(10);
            Assert.True(condition(), "waited ten seconds for this and it did not happen");
        }

        [Theory]
        [InlineData(PrintQueueStatus.PaperOut, "Out of paper", true)]
        [InlineData(PrintQueueStatus.PaperJam, "Paper jam", true)]
        [InlineData(PrintQueueStatus.Offline, "Offline", true)]
        [InlineData(PrintQueueStatus.Paused, "Paused", true)]
        [InlineData(PrintQueueStatus.Printing, "Printing", false)]
        [InlineData(PrintQueueStatus.None, "Ready", false)]
        // a busy or warming-up printer is not a fault
        [InlineData(PrintQueueStatus.WarmingUp | PrintQueueStatus.Busy, "Ready", false)]
        public void A_printers_state_is_put_into_words_and_a_fault_stands_out(PrintQueueStatus status, string english, bool needsLook)
        {
            (string text, bool look) = PrinterWords.Printer(status);
            Assert.Equal(AutoTranslate.Text(english), text);
            Assert.Equal(needsLook, look);
        }

        [Fact]
        public void Every_fault_is_named_and_the_worst_comes_first()
        {
            Assert.Equal(AutoTranslate.Text("Paper jam") + " · " + AutoTranslate.Text("Out of paper") + " · " + AutoTranslate.Text("Paused"),
                PrinterWords.Printer(PrintQueueStatus.Paused | PrintQueueStatus.PaperOut | PrintQueueStatus.PaperJam).Text);
            var texts = new[] { PrintQueueStatus.PaperJam, PrintQueueStatus.PaperOut, PrintQueueStatus.PaperProblem, PrintQueueStatus.NoToner, PrintQueueStatus.DoorOpen,
                PrintQueueStatus.OutputBinFull, PrintQueueStatus.Offline, PrintQueueStatus.Error, PrintQueueStatus.UserIntervention, PrintQueueStatus.Paused }
                .Select(s => PrinterWords.Printer(s).Text).ToList();
            Assert.Equal(texts.Count, texts.Distinct().Count());
            Assert.All(texts, t => Assert.NotEqual(AutoTranslate.Text("Ready"), t));
            Assert.Contains(AutoTranslate.Text("Low on ink or toner"), PrinterWords.Printer(PrintQueueStatus.TonerLow).Text);
            Assert.False(PrinterWords.Printer(PrintQueueStatus.TonerLow).NeedsLook);
        }

        [Fact]
        public void A_document_says_which_page_it_is_on_while_it_prints_and_why_it_waits_otherwise()
        {
            Assert.Equal(AutoTranslate.Text("page 2 of 9"), PrinterWords.Document(Letter(printed: 1)));
            Assert.Equal(AutoTranslate.Text("Waiting"), PrinterWords.Document(Tickets(PrintJobStatus.None)));
            Assert.Equal(AutoTranslate.Text("Paused"), PrinterWords.Document(Letter(PrintJobStatus.Printing | PrintJobStatus.Paused)));
            Assert.Equal(AutoTranslate.Text("Out of paper"), PrinterWords.Document(Letter(PrintJobStatus.PaperOut)));
            Assert.Equal(AutoTranslate.Text("Error"), PrinterWords.Document(Letter(PrintJobStatus.Error)));
            Assert.True(PrinterWords.Finished(Letter(PrintJobStatus.Printed)));
            Assert.False(PrinterWords.Finished(Letter()));
        }

        [Fact]
        public async Task The_printers_are_listed_with_the_default_first_and_what_waits_at_each()
        {
            var model = new PrintersModel(Offices());

            await model.RefreshAsync();

            Assert.Equal(new[] { Office, Kitchen }, model.Printers.Select(p => p.Name));
            Assert.True(model.Printers[0].IsDefault);
            Assert.Same(model.Printers[0], model.Selected);
            Assert.Equal(new[] { "Letter.pdf", "Tickets.pdf" }, model.Printers[0].Documents.Select(d => d.Name));
            Assert.Equal(AutoTranslate.Text("Out of paper"), model.Printers[1].State);
            Assert.True(model.Printers[1].NeedsLook);
            Assert.True(model.Printers[1].NothingWaiting);
        }

        [Fact]
        public async Task Cancel_goes_to_the_document_that_was_clicked_and_the_list_then_shows_what_is_left()
        {
            FakePrintSystem system = Offices();
            var model = new PrintersModel(system);
            await model.RefreshAsync();
            PrinterRow office = model.Printers[0];
            DocumentRow tickets = office.Documents[1];

            await model.CancelDocumentAsync(office, tickets);

            Assert.Equal(new[] { $"cancel|{Office}|7" }, system.Calls);
            Assert.Equal(new[] { "Letter.pdf" }, office.Documents.Select(d => d.Name));
        }

        [Fact]
        public async Task Pause_and_continue_go_to_the_printer_and_the_row_shows_the_answer()
        {
            FakePrintSystem system = Offices();
            var model = new PrintersModel(system);
            await model.RefreshAsync();
            PrinterRow office = model.Printers[0];

            await model.PausePrinterAsync(office);
            Assert.True(office.IsPaused);
            Assert.Equal($"{Office}, {office.State}", office.ToString());   // what a screen reader calls the row
            Assert.Equal(AutoTranslate.Text("Continue printing"), office.PauseLabel);
            await model.PauseDocumentAsync(office, office.Documents[0]);
            Assert.Equal(AutoTranslate.Text("Continue"), office.Documents[0].PauseLabel);
            await model.PausePrinterAsync(office);

            Assert.False(office.IsPaused);
            Assert.Equal(new[] { $"pause|{Office}", $"pause|{Office}|12", $"resume|{Office}" }, system.Calls);
        }

        [Fact]
        public async Task A_new_default_goes_to_the_right_printer_and_moves_to_the_top()
        {
            FakePrintSystem system = Offices();
            var model = new PrintersModel(system);
            await model.RefreshAsync();

            await model.SetDefaultAsync(model.Printers[1]);

            Assert.Equal(new[] { $"default|{Kitchen}" }, system.Calls);
            Assert.Equal(new[] { Kitchen, Office }, model.Printers.Select(p => p.Name));
            Assert.True(model.Printers[0].IsDefault);
            Assert.False(model.Printers[1].IsDefault);
        }

        [Fact]
        public async Task A_refusal_is_told_in_plain_words_and_nothing_on_the_row_changes()
        {
            FakePrintSystem system = Offices();
            system.ActionsFail = new PrintServiceException(PrintProblem.AccessDenied, "Access is denied");
            var model = new PrintersModel(system);
            await model.RefreshAsync();
            PrinterRow office = model.Printers[0];

            await model.CancelDocumentAsync(office, office.Documents[0]);
            Assert.Equal(AutoTranslate.Text("Windows did not allow that. Pausing a printer, or cancelling a document that belongs to someone else, needs more rights than this account has."), model.Message);
            Assert.Equal(2, office.Documents.Count);

            system.ActionsFail = null;
            await model.PausePrinterAsync(office);
            Assert.Equal("", model.Message);
        }

        [Fact]
        public async Task A_stopped_print_service_is_said_in_words_and_the_list_comes_back_when_it_runs()
        {
            FakePrintSystem system = Offices();
            system.ListFails = new PrintServiceException(PrintProblem.NoService);
            var model = new PrintersModel(system);

            await model.RefreshAsync();

            Assert.Empty(model.Printers);
            Assert.Equal(AutoTranslate.Text("Windows' print service is not running, so there are no printers to show."), model.ListingProblem);

            system.ListFails = null;
            await model.RefreshAsync();

            Assert.Equal("", model.ListingProblem);
            Assert.Equal(2, model.Printers.Count);
        }

        [Fact]
        public async Task A_printer_that_cannot_be_reached_says_so_and_the_others_still_show()
        {
            var model = new PrintersModel(new Unreachable(Offices(), Kitchen));

            await model.RefreshAsync();

            Assert.Equal(AutoTranslate.Text("Not reachable"), model.Printers.Single(p => p.Name == Kitchen).State);
            Assert.True(model.Printers.Single(p => p.Name == Kitchen).NeedsLook);
            Assert.Equal(2, model.Printers.Single(p => p.Name == Office).Documents.Count);
        }

        [Fact]
        public async Task A_slow_printer_holds_back_no_other_and_the_rows_keep_their_buttons_between_looks()
        {
            FakePrintSystem system = Offices();
            system.SlowPrinter = Office;
            system.Gate = new ManualResetEventSlim();
            var model = new PrintersModel(system);

            Task first = model.RefreshAsync();
            await WaitFor(() => model.Printers.Count == 2 && model.Printers[1].State.Length > 0);
            PrinterRow office = model.Printers[0];
            Assert.True(office.IsWorking);
            Assert.Equal("", office.State);

            system.Gate.Set();
            await first;
            Assert.False(office.IsWorking);
            DocumentRow letter = office.Documents[0];

            // the next look finds the letter further on, the tickets printed and a new document: same rows, updated
            system.Printers[Office].Documents.Clear();
            system.Printers[Office].Documents.AddRange(new[] { Letter(printed: 4), Tickets(PrintJobStatus.Printed), new PrintedDocument(15, "Menu.docx", 1, 0, PrintJobStatus.None) });
            await model.RefreshAsync();

            Assert.Same(letter, office.Documents[0]);
            Assert.Equal(AutoTranslate.Text("page 5 of 9"), letter.Detail);
            Assert.Equal(new[] { "Letter.pdf", "Menu.docx" }, office.Documents.Select(d => d.Name));
        }

        [Fact]
        public async Task A_cancelled_document_does_not_come_back_when_an_older_slow_answer_arrives_after_the_cancel()
        {
            FakePrintSystem system = Offices();
            system.SlowPrinter = Office;
            system.Gate = new ManualResetEventSlim();
            var model = new PrintersModel(system);
            Task first = model.RefreshAsync();
            await WaitFor(() => model.Printers.Count == 2 && model.Printers[0].IsWorking);
            PrinterRow office = model.Printers[0];
            Assert.Empty(office.Documents);

            // the first answer is still on its way; the user cancels the tickets meanwhile and sees the list without them
            await model.CancelDocumentAsync(office, new DocumentRow(Tickets()));
            Assert.Equal(new[] { "Letter.pdf" }, office.Documents.Select(d => d.Name));

            system.Gate.Set();
            await first;

            Assert.Equal(new[] { "Letter.pdf" }, office.Documents.Select(d => d.Name));
        }

        /// <summary>A system where one printer cannot be read.</summary>
        private sealed class Unreachable : IPrintSystem
        {
            private readonly IPrintSystem _inner;
            private readonly string _away;

            public Unreachable(IPrintSystem inner, string away)
            {
                _inner = inner;
                _away = away;
            }

            public PrinterList ListPrinters() => _inner.ListPrinters();

            public PrinterState ReadPrinter(string printer) =>
                printer == _away ? throw new PrintServiceException(PrintProblem.NotReachable) : _inner.ReadPrinter(printer);

            public void SetDefault(string printer) => _inner.SetDefault(printer);
            public void SetPaused(string printer, bool paused) => _inner.SetPaused(printer, paused);
            public void SetDocumentPaused(string printer, int document, bool paused) => _inner.SetDocumentPaused(printer, document, paused);
            public void CancelDocument(string printer, int document) => _inner.CancelDocument(printer, document);
        }
    }
}
