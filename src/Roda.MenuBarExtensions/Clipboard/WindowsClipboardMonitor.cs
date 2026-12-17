// Roda addition (13 Dec 2026, ROADMAP 1643A, 2923A, 2926A). Licensed under the Apache License 2.0.
// Event-driven Win32 clipboard monitor using AddClipboardFormatListener / WM_CLIPBOARDUPDATE (zero polling).
// Retry, token cancellation, and privacy-first reading modeled on Jeric-X/SyncClipboard
// (Copyright (c) 2022 JericX, MIT License; see THIRD-PARTY-NOTICES.md).
using ManagedShell.Common.Logging;
using Roda.Clipboard;
using Roda.Common;
using System;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions.Clipboard
{
    internal sealed class WindowsClipboardMonitor : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly Action<ClipboardCapture> _onCapture;
        private readonly ClipboardChangeTokenSource _changeTokens = new ClipboardChangeTokenSource();
        private HwndSource _hwndSource;
        private uint _lastObservedSequence;
        private uint _ignoredSequence;
        private bool _disposed;

        public WindowsClipboardMonitor(Dispatcher dispatcher, Action<ClipboardCapture> onCapture)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _onCapture = onCapture ?? throw new ArgumentNullException(nameof(onCapture));
        }

        public void Start()
        {
            if (_disposed || _hwndSource != null) return;
            var p = new HwndSourceParameters("RodaClipboardListener")
            {
                Width = 0,
                Height = 0,
                PositionX = 0,
                PositionY = 0,
                WindowStyle = 0,
                ParentWindow = WindowsClipboardInterop.HWND_MESSAGE
            };
            _hwndSource = new HwndSource(p);
            _hwndSource.AddHook(WndProc);
            _lastObservedSequence = WindowsClipboardInterop.GetClipboardSequenceNumber();

            if (!WindowsClipboardInterop.AddClipboardFormatListener(_hwndSource.Handle))
            {
                ShellLogger.Warning($"Clipboard monitor: AddClipboardFormatListener failed (err={Marshal.GetLastWin32Error()}).");
            }
            else
            {
                ShellLogger.Info("Clipboard monitor: listening for WM_CLIPBOARDUPDATE.");
            }
        }

        /// <summary>Tells the monitor to ignore the clipboard sequence number written by Roda itself.</summary>
        public void IgnoreSequence(uint sequenceNumber)
        {
            _ignoredSequence = sequenceNumber;
            _lastObservedSequence = sequenceNumber;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WindowsClipboardInterop.WM_CLIPBOARDUPDATE && !_disposed)
            {
                uint seq = WindowsClipboardInterop.GetClipboardSequenceNumber();
                if (seq != 0 && (seq == _ignoredSequence || seq == _lastObservedSequence))
                {
                    return IntPtr.Zero;
                }
                _lastObservedSequence = seq;

                ClipboardChangeToken changeToken = _changeTokens.StartNext();
                _ = HandleClipboardUpdateAsync(seq, changeToken);
            }
            return IntPtr.Zero;
        }

        private async Task HandleClipboardUpdateAsync(uint sequenceNumber, ClipboardChangeToken changeToken)
        {
            using (changeToken)
            {
                CancellationToken ct = changeToken.Token;
                try
                {
                    // Short settle window so apps using delayed rendering finish posting formats
                    await Task.Delay(40, ct).ConfigureAwait(false);

                    int[] backoffs = { 50, 80, 120, 180, 250, 350 };
                    for (int attempt = 0; attempt <= backoffs.Length; attempt++)
                    {
                        ct.ThrowIfCancellationRequested();

                        if (!await NativeClipboardAccess.Semaphore.WaitAsync(1500, ct).ConfigureAwait(false))
                        {
                            ShellLogger.Warning($"Clipboard monitor: seq={sequenceNumber} timed out waiting for Roda clipboard lock.");
                            return;
                        }

                        try
                        {
                            ct.ThrowIfCancellationRequested();

                            // If another update already happened, let that newer handler take over
                            uint currentSeq = WindowsClipboardInterop.GetClipboardSequenceNumber();
                            if (currentSeq != 0 && currentSeq != sequenceNumber)
                            {
                                return;
                            }

                            var (status, capture, detail) = await _dispatcher.InvokeAsync(
                                () => ReadClipboardOnStaThread(sequenceNumber),
                                DispatcherPriority.Normal,
                                ct);

                            if (status == ReadStatus.Success && capture != null)
                            {
                                _onCapture(capture);
                                return;
                            }
                            if (status == ReadStatus.Skipped)
                            {
                                if (!string.IsNullOrEmpty(detail))
                                {
                                    ShellLogger.Info($"Clipboard monitor: seq={sequenceNumber} skipped ({detail}).");
                                }
                                return;
                            }

                            if (attempt == backoffs.Length)
                            {
                                ShellLogger.Warning($"Clipboard monitor: seq={sequenceNumber} read failed after {attempt + 1} tries ({detail}; held by {ClipboardWrite.DescribeLockHolder()}).");
                                return;
                            }
                        }
                        finally
                        {
                            NativeClipboardAccess.Semaphore.Release();
                        }

                        await Task.Delay(backoffs[attempt], ct).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Superseded by a newer clipboard change or shutdown
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"Clipboard monitor: seq={sequenceNumber} unexpected error: {ex.Message}");
                }
            }
        }

        private enum ReadStatus { Success, Retry, Skipped }

        // The privacy flags and the data must belong to the same clipboard content (card 3411): if the sequence number moved on
        // before or during the read, the capture is dropped and the newer change's own handler reads it.
        private (ReadStatus Status, ClipboardCapture Capture, string Detail) ReadClipboardOnStaThread(uint seq)
        {
            if (!StillSequence(seq)) return (ReadStatus.Skipped, null, "the clipboard changed again");
            var result = ReadClipboardUnchecked();
            if (result.Status == ReadStatus.Success && !StillSequence(seq)) return (ReadStatus.Skipped, null, "the clipboard changed again while it was read");
            return result;
        }

        private static bool StillSequence(uint seq)
        {
            uint now = WindowsClipboardInterop.GetClipboardSequenceNumber();
            return now == 0 || now == seq;
        }

        private (ReadStatus Status, ClipboardCapture Capture, string Detail) ReadClipboardUnchecked()
        {
            IntPtr hwnd = _hwndSource?.Handle ?? IntPtr.Zero;
            ClipboardInspection info = WindowsClipboardInterop.InspectClipboard(hwnd);
            if (!info.Opened)
            {
                return (ReadStatus.Retry, null, $"OpenClipboard failed (err={Marshal.GetLastWin32Error()})");
            }

            if (info.ExcludeFromMonitor || !info.CanIncludeInHistory)
            {
                return (ReadStatus.Skipped, null, $"privacy flag from {info.SourceApp}");
            }

            if (!info.HasFileDrop && !info.HasImage && !info.HasUnicodeText)
            {
                if (info.FormatNames.Count == 0)
                {
                    return (ReadStatus.Skipped, null, ""); // empty clipboard (e.g. Clipboard.Clear)
                }
                string formats = string.Join(", ", info.FormatNames.Take(6));
                return (ReadStatus.Skipped, null, $"unsupported formats [{formats}] from {info.SourceApp}");
            }

            try
            {
                // Priority 1: Copied files/folders (2923A)
                if (info.HasFileDrop && System.Windows.Clipboard.ContainsFileDropList())
                {
                    StringCollection drop = System.Windows.Clipboard.GetFileDropList();
                    if (drop != null && drop.Count > 0)
                    {
                        string[] paths = drop.Cast<string>().Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
                        if (paths.Length > 0)
                        {
                            return (ReadStatus.Success, new ClipboardCapture
                            {
                                Kind = ClipboardItemKind.Files,
                                FilePaths = paths,
                                SourceApp = info.SourceApp,
                                SourceExePath = info.SourceExePath,
                                ExcludeFromMonitor = info.ExcludeFromMonitor,
                                CanIncludeInHistory = info.CanIncludeInHistory
                            }, "");
                        }
                    }
                }

                // Priority 2: Image (PNG stream preferred for transparency, fallback to WPF BitmapSource / DIB)
                if (info.HasImage)
                {
                    ClipboardCapture imgCapture = TryReadImage(info);
                    if (imgCapture != null)
                    {
                        return (ReadStatus.Success, imgCapture, "");
                    }
                }

                // Priority 3: Unicode text
                if (info.HasUnicodeText && System.Windows.Clipboard.ContainsText(TextDataFormat.UnicodeText))
                {
                    string text = System.Windows.Clipboard.GetText(TextDataFormat.UnicodeText);
                    if (!string.IsNullOrEmpty(text))
                    {
                        return (ReadStatus.Success, new ClipboardCapture
                        {
                            Kind = ClipboardItemKind.Text,
                            Text = text,
                            SourceApp = info.SourceApp,
                            SourceExePath = info.SourceExePath,
                            ExcludeFromMonitor = info.ExcludeFromMonitor,
                            CanIncludeInHistory = info.CanIncludeInHistory
                        }, "");
                    }
                }

                string advertised = string.Join(", ", info.FormatNames.Take(6));
                return (ReadStatus.Retry, null, $"formats advertised [{advertised}] returned empty from {info.SourceApp}");
            }
            catch (ExternalException ex)
            {
                return (ReadStatus.Retry, null, $"{ex.GetType().Name} hr=0x{ex.ErrorCode:X8} from {info.SourceApp}: {ex.Message}");
            }
        }

        private static ClipboardCapture TryReadImage(ClipboardInspection info)
        {
            if (info.HasPngFormat)
            {
                try
                {
                    IDataObject data = System.Windows.Clipboard.GetDataObject();
                    if (data != null && data.GetDataPresent("PNG") && data.GetData("PNG") is Stream stream)
                    {
                        using (stream)
                        using (var ms = new MemoryStream())
                        {
                            stream.CopyTo(ms);
                            byte[] png = ms.ToArray();
                            if (png.Length > 0)
                            {
                                var (w, h, pixelHash) = WpfClipboardImageCodec.InspectPngBytes(png);
                                return new ClipboardCapture
                                {
                                    Kind = ClipboardItemKind.Image,
                                    PngBytes = png,
                                    ImageWidth = w,
                                    ImageHeight = h,
                                    PixelHash = pixelHash,
                                    SourceApp = info.SourceApp,
                                    SourceExePath = info.SourceExePath,
                                    ExcludeFromMonitor = info.ExcludeFromMonitor,
                                    CanIncludeInHistory = info.CanIncludeInHistory
                                };
                            }
                        }
                    }
                }
                catch
                {
                    // Fall through to WPF GetImage()
                }
            }

            if (System.Windows.Clipboard.ContainsImage())
            {
                BitmapSource bmp = System.Windows.Clipboard.GetImage();
                if (bmp != null && bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
                {
                    var (png, w, h, pixelHash) = WpfClipboardImageCodec.EncodePng(bmp);
                    return new ClipboardCapture
                    {
                        Kind = ClipboardItemKind.Image,
                        PngBytes = png,
                        ImageWidth = w,
                        ImageHeight = h,
                        PixelHash = pixelHash,
                        SourceApp = info.SourceApp,
                        SourceExePath = info.SourceExePath,
                        ExcludeFromMonitor = info.ExcludeFromMonitor,
                        CanIncludeInHistory = info.CanIncludeInHistory
                    };
                }
            }

            return null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _changeTokens.Dispose();
            if (_hwndSource != null)
            {
                try { WindowsClipboardInterop.RemoveClipboardFormatListener(_hwndSource.Handle); } catch { }
                _hwndSource.RemoveHook(WndProc);
                _hwndSource.Dispose();
                _hwndSource = null;
            }
        }
    }
}
