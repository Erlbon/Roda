// Roda addition (24 Dec 2026, card 4277A). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
// Windows' print service through System.Printing. The default printer is read and set with winspool's own two calls instead:
// System.Printing would open the default printer to read it, and a network printer that is away can make that wait for
// many seconds before a single name has been listed.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Printing;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Roda.ActionCentre.Printers
{
    public sealed class SpoolerPrintSystem : IPrintSystem
    {
        private enum Step { Server, Queue, Document }

        public PrinterList ListPrinters() => Run(Step.Server, () =>
        {
            var names = new List<string>();
            using (var server = new LocalPrintServer())
            using (var queues = server.GetPrintQueues(new[] { PrintQueueIndexedProperty.Name },
                       new[] { EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections }))
            {
                foreach (PrintQueue queue in queues)
                {
                    names.Add(queue.Name);
                    queue.Dispose();
                }
            }
            return new PrinterList(names, DefaultPrinter(), WindowsChoosesTheDefault());
        });

        public PrinterState ReadPrinter(string printer) => Run(Step.Queue, () =>
        {
            using var server = new LocalPrintServer();
            using var queue = new PrintQueue(server, printer, new[] { PrintQueueIndexedProperty.QueueStatus });
            PrintQueueStatus status = queue.QueueStatus;
            var documents = new List<PrintedDocument>();
            using var jobs = queue.GetPrintJobInfoCollection();
            foreach (PrintSystemJobInfo job in jobs)
            {
                using (job) documents.Add(new PrintedDocument(job.JobIdentifier, job.JobName, job.NumberOfPages, job.NumberOfPagesPrinted, job.JobStatus));
            }
            return new PrinterState(status, documents);
        });

        public void SetDefault(string printer) => Run(Step.Queue, () =>
        {
            if (!SetDefaultPrinter(printer)) throw new Win32Exception(Marshal.GetLastWin32Error());
            return 0;
        });

        public void SetPaused(string printer, bool paused) => Run(Step.Queue, () =>
        {
            using var server = new LocalPrintServer();
            using var queue = new PrintQueue(server, printer, PrintSystemDesiredAccess.AdministratePrinter);
            if (paused) queue.Pause(); else queue.Resume();
            return 0;
        });

        public void SetDocumentPaused(string printer, int document, bool paused) => Run(Step.Document, () =>
        {
            using var server = new LocalPrintServer();
            using var queue = new PrintQueue(server, printer);
            using var job = PrintSystemJobInfo.Get(queue, document);
            if (paused) job.Pause(); else job.Resume();
            return 0;
        });

        public void CancelDocument(string printer, int document) => Run(Step.Document, () =>
        {
            using var server = new LocalPrintServer();
            using var queue = new PrintQueue(server, printer);
            using var job = PrintSystemJobInfo.Get(queue, document);
            job.Cancel();
            return 0;
        });

        private static T Run<T>(Step step, Func<T> work)
        {
            try { return work(); }
            catch (Exception ex) { throw Classify(ex, step); }
        }

        /// <summary>The Win32 error behind the exception tells what went wrong; Windows' own message is kept for the ones we do
        /// not know. The same "server not there" errors mean the print service itself is down when the local server is
        /// asked, and a printer that is away when one printer is.</summary>
        private static PrintServiceException Classify(Exception ex, Step step)
        {
            string windowsSaid = Innermost(ex).Message;
            PrintProblem problem = Win32Error(ex) switch
            {
                5 => PrintProblem.AccessDenied,
                1722 or 1726 or 1753 or 1060 => step == Step.Server ? PrintProblem.NoService : PrintProblem.NotReachable,
                51 or 53 or 64 or 121 or 1231 => PrintProblem.NotReachable,
                1801 or 1905 => PrintProblem.Gone,
                87 when step == Step.Document => PrintProblem.Gone,
                _ => PrintProblem.Other,
            };
            return new PrintServiceException(problem, windowsSaid, ex);
        }

        private static int Win32Error(Exception ex)
        {
            for (Exception e = ex; e != null; e = e.InnerException)
            {
                if (e is Win32Exception win32) return win32.NativeErrorCode;
                if ((e.HResult & 0xFFFF0000) == 0x80070000) return e.HResult & 0xFFFF;
            }
            return 0;
        }

        private static Exception Innermost(Exception ex)
        {
            while (ex.InnerException != null) ex = ex.InnerException;
            return ex;
        }

        private static string DefaultPrinter()
        {
            int size = 0;
            GetDefaultPrinter(null, ref size);
            if (size == 0) return null;
            var name = new StringBuilder(size);
            return GetDefaultPrinter(name, ref size) ? name.ToString() : null;
        }

        /// <summary>Windows' "Let Windows manage my default printer": on unless the user turned it off (a value of 1 in the
        /// user's Windows key). While it is on, Windows makes the printer used last the default.</summary>
        private static bool WindowsChoosesTheDefault()
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows");
            return !(key?.GetValue("LegacyDefaultPrinterMode") is int mode && mode == 1);
        }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDefaultPrinter(StringBuilder buffer, ref int size);

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDefaultPrinter(string printer);
    }
}
#endif
