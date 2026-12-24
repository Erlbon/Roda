// Roda addition (24 Dec 2026, card 4277A). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
// A printer's state, a document's state and Windows' refusals in plain words, in the language Roda shows.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Printing;
using static Roda.Common.Localization.AutoTranslate;

namespace Roda.ActionCentre.Printers
{
    public static class PrinterWords
    {
        private const PrintQueueStatus WantsAttention = PrintQueueStatus.UserIntervention | PrintQueueStatus.ManualFeed | PrintQueueStatus.OutOfMemory
            | PrintQueueStatus.PagePunt | PrintQueueStatus.NotAvailable | PrintQueueStatus.ServerUnknown | PrintQueueStatus.PendingDeletion;

        /// <summary>What a printer's row says: every fault that needs a look, worst first, else Printing or Ready.
        /// <c>NeedsLook</c> makes the row stand out; a paused printer does too, because nothing prints until it goes on.</summary>
        public static (string Text, bool NeedsLook) Printer(PrintQueueStatus status)
        {
            var words = new List<string>();
            if (Has(status, PrintQueueStatus.PaperJam)) words.Add(Text("Paper jam"));
            if (Has(status, PrintQueueStatus.PaperOut)) words.Add(Text("Out of paper"));
            else if (Has(status, PrintQueueStatus.PaperProblem)) words.Add(Text("Paper problem"));
            if (Has(status, PrintQueueStatus.NoToner)) words.Add(Text("Out of ink or toner"));
            if (Has(status, PrintQueueStatus.DoorOpen)) words.Add(Text("Cover open"));
            if (Has(status, PrintQueueStatus.OutputBinFull)) words.Add(Text("Output tray full"));
            if (Has(status, PrintQueueStatus.Offline)) words.Add(Text("Offline"));
            if (words.Count == 0 && Has(status, PrintQueueStatus.Error)) words.Add(Text("Error"));
            if (words.Count == 0 && Has(status, WantsAttention)) words.Add(Text("Needs attention"));
            if (Has(status, PrintQueueStatus.Paused)) words.Add(Text("Paused"));
            if (words.Count > 0) return (string.Join(" · ", words), true);

            string state = Text(Has(status, PrintQueueStatus.Printing) ? "Printing" : "Ready");
            return (Has(status, PrintQueueStatus.TonerLow) ? state + " · " + Text("Low on ink or toner") : state, false);
        }

        /// <summary>What a document's row says: the page it is on while it prints, else why it is not printing.</summary>
        public static string Document(PrintedDocument document)
        {
            PrintJobStatus status = document.Status;
            if (Has(status, PrintJobStatus.Error | PrintJobStatus.Blocked)) return Text("Error");
            if (Has(status, PrintJobStatus.PaperOut)) return Text("Out of paper");
            if (Has(status, PrintJobStatus.UserIntervention)) return Text("Needs attention");
            if (Has(status, PrintJobStatus.Offline)) return Text("Offline");
            if (Has(status, PrintJobStatus.Deleting)) return Text("Cancelling");
            if (Has(status, PrintJobStatus.Paused)) return Text("Paused");
            if (Has(status, PrintJobStatus.Printing))
                return document.Pages > 0 ? Text($"page {Math.Min(document.PagesPrinted + 1, document.Pages)} of {document.Pages}") : Text("Printing");
            if (Has(status, PrintJobStatus.Spooling)) return Text("Preparing");
            return Text("Waiting");
        }

        /// <summary>A document that has printed, or is gone, stays out of the list even if Windows keeps its entry for a while.</summary>
        public static bool Finished(PrintedDocument document) =>
            Has(document.Status, PrintJobStatus.Printed | PrintJobStatus.Completed | PrintJobStatus.Deleted | PrintJobStatus.Retained);

        /// <summary>Windows' refusal, or why something failed, as a sentence. Empty when nothing needs saying (the document was
        /// already gone: the list shows that by itself).</summary>
        public static string Problem(PrintServiceException problem) => problem.Problem switch
        {
            PrintProblem.NoService => Text("Windows' print service is not running, so there are no printers to show."),
            PrintProblem.AccessDenied => Text("Windows did not allow that. Pausing a printer, or cancelling a document that belongs to someone else, needs more rights than this account has."),
            PrintProblem.NotReachable => Text("The printer could not be reached."),
            PrintProblem.Gone => "",
            _ => Text($"Windows could not do that: {problem.Message}"),
        };

        /// <summary>What a printer's row says when it could not be read.</summary>
        public static string Unreadable(PrintServiceException problem) =>
            Text(problem.Problem is PrintProblem.NotReachable or PrintProblem.NoService ? "Not reachable" : "Cannot be read");

        private static bool Has(PrintQueueStatus status, PrintQueueStatus any) => (status & any) != 0;

        private static bool Has(PrintJobStatus status, PrintJobStatus any) => (status & any) != 0;
    }
}
#endif
