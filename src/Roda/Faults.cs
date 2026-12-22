// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2826: a fault switch for tests. The developer channel's "fault" command makes Roda fail on
// purpose, in the ways the shell robustness cards (docs/shell-robustness.md, ROADMAP 3an) must be tested against:
//
//   Roda.exe /ctl fault kind=ui                 an error nothing catches, on the UI thread
//   Roda.exe /ctl fault kind=pool               the same on a thread-pool thread
//   Roda.exe /ctl fault kind=timer              the same in a timer's tick on the UI thread
//   Roda.exe /ctl fault kind=hang seconds=N     the UI thread does nothing for N seconds (1..600)
//   Roda.exe /ctl fault kind=wait seconds=N     the UI thread waits for a task for N seconds (1..600)
//   Roda.exe /ctl fault kind=exit code=N        Roda ends at once with exit code N (0..255), with no tidying up
//   Roda.exe /ctl fault kind=kill               Roda is ended as Task Manager would end it
//
// It exists only where the control channel does: with "Developer channel" ticked in Roda's settings, for this user in
// this session, and never in RodaPE (this file and the channel's server are not compiled there). Each fault is made
// after the command's answer has gone out, so the script that asked gets its answer first.
#if !RODAPE
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Roda.Common;

namespace Roda
{
    /// <summary>The error a fault throws: its name in a log or an error box says it was asked for.</summary>
    internal sealed class FaultInjectedException : Exception
    {
        internal FaultInjectedException(FaultKind kind)
            : base("A fault made on purpose by the developer channel (fault kind=" + kind.ToString().ToLowerInvariant() + ").") { }
    }

    internal static class Faults
    {
        /// <summary>What to do once the answer has gone out. Runs on the control channel's own thread.</summary>
        internal static Action Plan(FaultRequest request, Dispatcher ui)
        {
            ManagedShell.Common.Logging.ShellLogger.Warning($"ControlChannel: fault kind={request.Kind.ToString().ToLowerInvariant()} asked for; Roda will fail on purpose.");
            // part=<name> (2830): the error is made inside that part's guard, as one in its own handler would be
            Action Fail(FaultKind kind)
            {
                Action fail = () => throw new FaultInjectedException(kind);
                if (request.Part == null) return fail;
                Roda.ActionCentre.Part part = Roda.ActionCentre.PartList.Main.Find(request.Part)
                    ?? throw new ControlException("No part called \"" + request.Part + "\"; /ctl parts lists them.");
                return part.Guard(fail);
            }

            switch (request.Kind)
            {
                case FaultKind.Ui:
                    // BeginInvoke, not InvokeAsync: an error in an InvokeAsync operation is kept in its task and
                    // never reaches the application's error handler.
                    Action uiFault = Fail(FaultKind.Ui);
                    return () => ui.BeginInvoke(DispatcherPriority.Normal, uiFault);
                case FaultKind.Pool:
                    Action poolFault = Fail(FaultKind.Pool);
                    return () => ThreadPool.QueueUserWorkItem(_ => poolFault());
                case FaultKind.Timer:
                    Action timerFault = Fail(FaultKind.Timer);
                    return () => ui.BeginInvoke(new Action(() =>
                    {
                        var timer = new DispatcherTimer(DispatcherPriority.Normal, ui) { Interval = TimeSpan.FromMilliseconds(50) };
                        timer.Tick += (s, e) =>
                        {
                            timer.Stop();
                            timerFault();
                        };
                        timer.Start();
                    }));
                case FaultKind.Hang:
                    int ms = request.Seconds * 1000;
                    return () => ui.BeginInvoke(DispatcherPriority.Send, new Action(() => Thread.Sleep(ms)));
                case FaultKind.Wait:
                    int waitMs = request.Seconds * 1000;
                    return () => ui.BeginInvoke(DispatcherPriority.Send, new Action(() => Task.Delay(waitMs).GetAwaiter().GetResult()));
                case FaultKind.Exit:
                    int code = request.Code;
                    return () => Environment.Exit(code);
                case FaultKind.Kill:
                    return () => Process.GetCurrentProcess().Kill();
                default:
                    throw new ControlException(FaultRequest.Usage);
            }
        }
    }
}
#endif
