// Roda addition (24 Dec 2026, card 4277A). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
// What the Printers window shows, kept apart from the window so a test can drive it with made-up printers. Every call to the
// print service runs on a background thread, one per printer, so a printer that is slow to answer holds back no other.
// Rows are updated in place (by printer name and document number), so a button never changes under the pointer.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Printing;
using System.Threading.Tasks;
using Roda.Common.Loading;
using Roda.Common.Localization;
using static Roda.Common.Localization.AutoTranslate;

namespace Roda.ActionCentre.Printers
{
    public abstract class PrintersViewModelBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Changed(params string[] names)
        {
            foreach (string name in names) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public sealed class DocumentRow : PrintersViewModelBase
    {
        private PrintedDocument _document;
        private bool _printerBusy;

        public DocumentRow(PrintedDocument document) => _document = document;

        public int Id => _document.Id;
        public string Name => _document.Name;
        public string Detail => PrinterWords.Document(_document);
        public bool IsPaused => (_document.Status & PrintJobStatus.Paused) != 0;
        public string PauseLabel => Text(IsPaused ? "Continue" : "Pause");
        /// <summary>What a screen reader says for the buttons: the label alone does not tell which document it is for.</summary>
        public string PauseName => Text(IsPaused ? $"Continue {AccessibleNames.Escape(Name)}" : $"Pause {AccessibleNames.Escape(Name)}");
        public string CancelName => Text($"Cancel {AccessibleNames.Escape(Name)}");
        /// <summary>The buttons work unless the document is already being cancelled or something is being done to its printer.</summary>
        public bool CanAct => !_printerBusy && (_document.Status & PrintJobStatus.Deleting) == 0;

        internal void Update(PrintedDocument document)
        {
            _document = document;
            Changed(nameof(Name), nameof(Detail), nameof(IsPaused), nameof(PauseLabel), nameof(PauseName), nameof(CancelName), nameof(CanAct));
        }

        internal void PrinterBusy(bool busy)
        {
            _printerBusy = busy;
            Changed(nameof(CanAct));
        }
    }

    public sealed class PrinterRow : PrintersViewModelBase
    {
        private static readonly TimeSpan WaitShownAfter = TimeSpan.FromSeconds(1);

        private PrintQueueStatus _status;
        private bool _hasData;
        private bool _isDefault;
        private bool _busy;
        private string _unreadable = "";
        private int _working;
        private DateTime _workingSince;
        private int _started;
        private int _shown;

        public PrinterRow(string name) => Name = name;

        public string Name { get; }
        public ObservableCollection<DocumentRow> Documents { get; } = new ObservableCollection<DocumentRow>();

        public bool IsDefault
        {
            get => _isDefault;
            internal set
            {
                if (_isDefault == value) return;
                _isDefault = value;
                Changed(nameof(IsDefault));
            }
        }

        /// <summary>The printer's state in words; empty until the printer has answered.</summary>
        public string State => _unreadable.Length > 0 ? _unreadable : _hasData ? PrinterWords.Printer(_status).Text : "";
        public bool NeedsLook => _unreadable.Length > 0 || _hasData && PrinterWords.Printer(_status).NeedsLook;
        public bool IsPaused => _hasData && (_status & PrintQueueStatus.Paused) != 0;
        public string PauseLabel => Text(IsPaused ? "Continue printing" : "Pause printing");
        public bool NothingWaiting => _hasData && Documents.Count == 0;
        public override string ToString() => State.Length > 0 ? $"{Name}, {State}" : Name;   // what a screen reader calls its row

        /// <summary>Something the user asked for is being done to this printer: its buttons wait.</summary>
        public bool Busy
        {
            get => _busy;
            internal set
            {
                _busy = value;
                foreach (DocumentRow document in Documents) document.PrinterBusy(value);
                Changed(nameof(Busy));
            }
        }

        public bool IsWorking => _working > 0;

        /// <summary>The wheel and the time show once the printer has kept us waiting for a second, so a quick answer shows no flicker.</summary>
        public bool ShowWait => IsWorking && DateTime.UtcNow - _workingSince >= WaitShownAfter;
        public string Elapsed => IsWorking ? WaitLine.Format(DateTime.UtcNow - _workingSince) : "";

        /// <summary>Starts a call to this printer; the number it returns is how new the answer will be.</summary>
        internal int BeginWork()
        {
            if (_working++ == 0) _workingSince = DateTime.UtcNow;
            Changed(nameof(IsWorking), nameof(ShowWait), nameof(Elapsed));
            return ++_started;
        }

        internal void EndWork()
        {
            _working--;
            Changed(nameof(IsWorking), nameof(ShowWait), nameof(Elapsed));
        }

        internal void Tick()
        {
            if (IsWorking) Changed(nameof(ShowWait), nameof(Elapsed));
        }

        /// <summary>An answer that was asked for before one already shown is out of date and is dropped.</summary>
        internal void Show(PrinterState state, int asked)
        {
            if (asked < _shown) return;
            _shown = asked;
            _status = state.Status;
            _hasData = true;
            _unreadable = "";
            Place(state.Documents.Where(d => !PrinterWords.Finished(d)).ToList());
            Changed(nameof(State), nameof(NeedsLook), nameof(IsPaused), nameof(PauseLabel), nameof(NothingWaiting));
        }

        internal void Fail(PrintServiceException problem, int asked)
        {
            if (asked < _shown) return;
            _shown = asked;
            _hasData = false;
            _unreadable = PrinterWords.Unreadable(problem);
            Documents.Clear();
            Changed(nameof(State), nameof(NeedsLook), nameof(IsPaused), nameof(PauseLabel), nameof(NothingWaiting));
        }

        private void Place(List<PrintedDocument> wanted)
        {
            for (int i = 0; i < wanted.Count; i++)
            {
                int at = IndexOfDocument(wanted[i].Id);
                if (at < 0)
                {
                    var added = new DocumentRow(wanted[i]);
                    added.PrinterBusy(_busy);
                    Documents.Insert(i, added);
                }
                else
                {
                    if (at != i) Documents.Move(at, i);
                    Documents[i].Update(wanted[i]);
                }
            }
            while (Documents.Count > wanted.Count) Documents.RemoveAt(Documents.Count - 1);
        }

        private int IndexOfDocument(int id)
        {
            for (int i = 0; i < Documents.Count; i++)
                if (Documents[i].Id == id) return i;
            return -1;
        }
    }

    public sealed class PrintersModel : PrintersViewModelBase
    {
        private readonly IPrintSystem _system;
        private PrinterRow _selected;
        private bool _listing;
        private bool _listedOnce;
        private bool _windowsChoosesDefault;
        private string _listingProblem = "";
        private string _message = "";

        public PrintersModel(IPrintSystem system) => _system = system;

        /// <summary>The default printer first, then the others by name.</summary>
        public ObservableCollection<PrinterRow> Printers { get; } = new ObservableCollection<PrinterRow>();

        public PrinterRow Selected
        {
            get => _selected;
            set
            {
                // the list sets null while its rows move or a Ctrl-click lifts the choice; one printer always stays chosen
                if (value == null && Printers.Count > 0)
                {
                    Changed(nameof(Selected));
                    return;
                }
                if (_selected == value) return;
                _selected = value;
                Message = "";
                Changed(nameof(Selected), nameof(DocumentsHeading));
            }
        }

        public string DocumentsHeading => _selected == null ? "" : Text($"Waiting at {_selected.Name}");

        /// <summary>The names are being listed; there is nothing to show yet.</summary>
        public bool IsListing => _listing;
        public bool AnyWorking => _listing || Printers.Any(p => p.IsWorking);

        /// <summary>Why no printers could be listed (the print service is not running, say); empty when they could.</summary>
        public string ListingProblem
        {
            get => _listingProblem;
            private set
            {
                _listingProblem = value;
                Changed(nameof(ListingProblem), nameof(NoPrintersNote));
            }
        }

        /// <summary>Said when Windows answered and there is no printer at all: an empty box would look broken.</summary>
        public string NoPrintersNote => _listedOnce && _listingProblem.Length == 0 && Printers.Count == 0 ? Text("There are no printers on this PC.") : "";

        /// <summary>What happened to the last thing the user asked for, when it did not go through; empty otherwise.</summary>
        public string Message
        {
            get => _message;
            private set
            {
                _message = value;
                Changed(nameof(Message));
            }
        }

        public string DefaultNote => _windowsChoosesDefault
            ? Text("Windows chooses the default printer by itself, so it can change when you print on another one. To keep your own choice, turn that off in Windows' printer settings.")
            : "";

        /// <summary>Lists the printers, then asks each one for its state, each in its own call. Skips a printer that is still being
        /// asked from the last time and does nothing while the names are still being listed.</summary>
        public async Task RefreshAsync()
        {
            if (_listing) return;
            SetListing(true);
            PrinterList list;
            try
            {
                list = await Task.Run(() => _system.ListPrinters());
            }
            catch (PrintServiceException problem)
            {
                Printers.Clear();
                Selected = null;
                ListingProblem = PrinterWords.Problem(problem);
                return;
            }
            finally
            {
                SetListing(false);
            }

            ListingProblem = "";
            Apply(list);
            await Task.WhenAll(Printers.Where(p => !p.IsWorking).ToList().Select(p => WorkAsync(p, null)));
        }

        public async Task SetDefaultAsync(PrinterRow printer)
        {
            Message = "";
            string name = printer.Name;
            try
            {
                await Task.Run(() => _system.SetDefault(name));
            }
            catch (PrintServiceException problem)
            {
                Message = PrinterWords.Problem(problem);
                return;
            }
            foreach (PrinterRow row in Printers) row.IsDefault = row == printer;
            Reorder();
        }

        public Task PausePrinterAsync(PrinterRow printer)
        {
            string name = printer.Name;
            bool pause = !printer.IsPaused;
            return ActAsync(printer, () => _system.SetPaused(name, pause));
        }

        public Task PauseDocumentAsync(PrinterRow printer, DocumentRow document)
        {
            string name = printer.Name;
            int id = document.Id;
            bool pause = !document.IsPaused;
            return ActAsync(printer, () => _system.SetDocumentPaused(name, id, pause));
        }

        public Task CancelDocumentAsync(PrinterRow printer, DocumentRow document)
        {
            string name = printer.Name;
            int id = document.Id;
            return ActAsync(printer, () => _system.CancelDocument(name, id));
        }

        /// <summary>Called by the window's clock while something waits, so the elapsed times count up.</summary>
        public void Tick()
        {
            foreach (PrinterRow row in Printers) row.Tick();
        }

        private async Task ActAsync(PrinterRow printer, Action action)
        {
            Message = "";
            printer.Busy = true;
            try
            {
                await WorkAsync(printer, action);
            }
            finally
            {
                printer.Busy = false;
            }
        }

        /// <summary>Does the action (if any), then reads the printer again, so the row shows what Windows now says.</summary>
        private async Task WorkAsync(PrinterRow printer, Action action)
        {
            int asked = printer.BeginWork();
            Changed(nameof(AnyWorking));
            try
            {
                if (action != null)
                {
                    try
                    {
                        await Task.Run(action);
                    }
                    catch (PrintServiceException problem)
                    {
                        Message = PrinterWords.Problem(problem);
                    }
                }
                string name = printer.Name;
                printer.Show(await Task.Run(() => _system.ReadPrinter(name)), asked);
            }
            catch (PrintServiceException problem) when (problem.Problem == PrintProblem.Gone)
            {
                Printers.Remove(printer);
                if (Selected == printer) Selected = Printers.FirstOrDefault();
                Changed(nameof(NoPrintersNote));
            }
            catch (PrintServiceException problem)
            {
                printer.Fail(problem, asked);
            }
            finally
            {
                printer.EndWork();
                Changed(nameof(AnyWorking));
            }
        }

        private void SetListing(bool listing)
        {
            _listing = listing;
            Changed(nameof(IsListing), nameof(AnyWorking));
        }

        private void Apply(PrinterList list)
        {
            _windowsChoosesDefault = list.WindowsChoosesDefault;
            Changed(nameof(DefaultNote));
            foreach (PrinterRow gone in Printers.Where(p => !list.Names.Contains(p.Name)).ToList()) Printers.Remove(gone);
            foreach (string name in list.Names)
                if (Printers.All(p => p.Name != name)) Printers.Add(new PrinterRow(name));
            foreach (PrinterRow row in Printers) row.IsDefault = string.Equals(row.Name, list.Default, StringComparison.OrdinalIgnoreCase);
            Reorder();
            if (Selected == null || !Printers.Contains(Selected)) Selected = Printers.FirstOrDefault(p => p.IsDefault) ?? Printers.FirstOrDefault();
            _listedOnce = true;
            Changed(nameof(NoPrintersNote));
        }

        private void Reorder()
        {
            List<PrinterRow> wanted = Printers.OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            for (int i = 0; i < wanted.Count; i++)
            {
                int at = Printers.IndexOf(wanted[i]);
                if (at != i) Printers.Move(at, i);
            }
        }
    }
}
#endif
