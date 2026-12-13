// Roda addition (13 Dec 2026, ROADMAP 1643A, 2922A, 2923A). Licensed under the Apache License 2.0.
using ManagedShell.Common.Logging;
using Roda.Clipboard;
using Roda.Common;
using System;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Roda.MenuBarExtensions.Clipboard
{
    internal static class WindowsClipboardWriter
    {
        /// <summary>
        /// Writes a history entry back to the Windows clipboard with flush (copy: true) and retries.
        /// Must be called on the WPF STA UI thread.
        /// </summary>
        public static (bool Ok, uint SequenceNumber, string Error) WriteEntry(ClipboardHistoryStore store, ClipboardEntry entry)
        {
            if (store == null || entry == null) return (false, 0, "No entry selected.");

            if (!NativeClipboardAccess.Semaphore.Wait(2000))
            {
                string msg = $"Clipboard busy (held by {ClipboardWrite.DescribeLockHolder()}).";
                ShellLogger.Warning($"Clipboard write: timed out waiting for Roda semaphore ({msg})");
                return (false, 0, msg);
            }

            try
            {
                switch (entry.Kind)
                {
                    case ClipboardItemKind.Text:
                    {
                        string text = store.GetFullText(entry);
                        var data = new DataObject();
                        data.SetText(text, TextDataFormat.UnicodeText);
                        bool ok = ClipboardWrite.Try(() => System.Windows.Clipboard.SetDataObject(data, copy: true));
                        uint seq = WindowsClipboardInterop.GetClipboardSequenceNumber();
                        return ok ? (true, seq, "") : (false, seq, $"Clipboard held by {ClipboardWrite.DescribeLockHolder()}");
                    }
                    case ClipboardItemKind.Image:
                    {
                        string path = store.GetBlobFullPath(entry);
                        if (string.IsNullOrEmpty(path) || !File.Exists(path))
                        {
                            return (false, 0, "The saved image file is missing.");
                        }
                        byte[] pngBytes = File.ReadAllBytes(path);
                        BitmapImage bitmap = WpfClipboardImageCodec.LoadFullImage(pngBytes);
                        using var pngStream = new MemoryStream(pngBytes, writable: false);
                        var data = new DataObject();
                        data.SetImage(bitmap);
                        data.SetData("PNG", pngStream, autoConvert: false);
                        bool ok = ClipboardWrite.Try(() => System.Windows.Clipboard.SetDataObject(data, copy: true));
                        uint seq = WindowsClipboardInterop.GetClipboardSequenceNumber();
                        return ok ? (true, seq, "") : (false, seq, $"Clipboard held by {ClipboardWrite.DescribeLockHolder()}");
                    }
                    case ClipboardItemKind.Files:
                    {
                        var paths = store.GetFilePaths(entry);
                        if (paths.Count == 0) return (false, 0, "No file paths in this entry.");
                        var col = new StringCollection();
                        foreach (string p in paths) col.Add(p);
                        var data = new DataObject();
                        data.SetFileDropList(col);
                        bool ok = ClipboardWrite.Try(() => System.Windows.Clipboard.SetDataObject(data, copy: true));
                        uint seq = WindowsClipboardInterop.GetClipboardSequenceNumber();
                        return ok ? (true, seq, "") : (false, seq, $"Clipboard held by {ClipboardWrite.DescribeLockHolder()}");
                    }
                    default:
                        return (false, 0, "Unsupported clipboard entry kind.");
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Clipboard write: failed for {entry.Kind} ({entry.Id}): {ex.Message}");
                return (false, 0, ex.Message);
            }
            finally
            {
                NativeClipboardAccess.Semaphore.Release();
            }
        }
    }
}
