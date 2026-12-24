// Roda addition (24 Dec 2026, card 4277A). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
// What the Printers window asks of Windows' print service, kept in one small layer so a test can put made-up printers in
// its place: the tests never touch a real printer (a network printer can make a call wait for many seconds).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Printing;

namespace Roda.ActionCentre.Printers
{
    /// <summary>Every call is made on a background thread and may be slow. System.Printing objects must be used on the
    /// thread that made them, so an implementation makes, uses and disposes them inside one call and hands back plain data.
    /// A failure is a <see cref="PrintServiceException"/>.</summary>
    public interface IPrintSystem
    {
        /// <summary>The names of the printers and which one is the default; asks no printer a question.</summary>
        PrinterList ListPrinters();
        /// <summary>One printer's state and the documents waiting at it; asks this printer, so it can be slow.</summary>
        PrinterState ReadPrinter(string printer);
        void SetDefault(string printer);
        void SetPaused(string printer, bool paused);
        void SetDocumentPaused(string printer, int document, bool paused);
        void CancelDocument(string printer, int document);
    }

    public sealed record PrinterList(IReadOnlyList<string> Names, string Default, bool WindowsChoosesDefault);

    public sealed record PrinterState(PrintQueueStatus Status, IReadOnlyList<PrintedDocument> Documents);

    public sealed record PrintedDocument(int Id, string Name, int Pages, int PagesPrinted, PrintJobStatus Status);

    public enum PrintProblem
    {
        /// <summary>The print service is stopped, or this Windows has none.</summary>
        NoService,
        /// <summary>Windows refused: the account lacks the right (pausing a printer, cancelling someone else's document).</summary>
        AccessDenied,
        NotReachable,
        /// <summary>The printer or the document is not there any more.</summary>
        Gone,
        Other,
    }

    public sealed class PrintServiceException : Exception
    {
        public PrintProblem Problem { get; }

        public PrintServiceException(PrintProblem problem, string windowsSaid = null, Exception inner = null)
            : base(windowsSaid ?? problem.ToString(), inner)
        {
            Problem = problem;
        }
    }
}
#endif
