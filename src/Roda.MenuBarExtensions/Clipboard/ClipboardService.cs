// Roda addition (13 Dec 2026, ROADMAP 1643A, 2920A-2927A). Licensed under the Apache License 2.0.
using ManagedShell.Common.Logging;
using Roda.Clipboard;
using Roda.Common;
using Roda.Places;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions.Clipboard
{
    /// <summary>
    /// Coordinates Roda's desktop clipboard history store, Win32 clipboard listener, foreground window tracker,
    /// and pop-up window (desktop build only; excluded from RodaPE per 2927A).
    /// </summary>
    internal sealed class ClipboardService : IDisposable
    {
        public static ClipboardService Instance { get; private set; }

        private readonly Settings _settings;
        private readonly Dispatcher _dispatcher;
        private WindowsClipboardMonitor _monitor;
        private ForegroundWindowTracker _foregroundTracker;
        private ClipboardPopupWindow _popup;
        private bool _disposed;

        private ClipboardService(Settings settings, Dispatcher dispatcher)
        {
            _settings = settings;
            _dispatcher = dispatcher;
            Store = new ClipboardHistoryStore(RodaFolder.Clipboard, BuildOptions(settings), w => ShellLogger.Warning(w));
            Store.Changed += OnStoreChanged;
            _settings.PropertyChanged += OnSettingsChanged;
        }

        public ClipboardHistoryStore Store { get; }

        public static void Start(Settings settings)
        {
            if (settings == null) return;
            Dispatcher dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null) return;

            if (Instance != null) return;
            var svc = new ClipboardService(settings, dispatcher);
            Instance = svc;
            svc.ApplyEnabledState();
        }

        public static void Stop()
        {
            ClipboardService svc = Instance;
            Instance = null;
            svc?.Dispose();
        }

        private void ApplyEnabledState()
        {
            if (_disposed) return;

            if (_settings.EnableClipboardHistory)
            {
                Store.Options = BuildOptions(_settings);
                if (_monitor == null)
                {
                    Store.Load();
                    _foregroundTracker = new ForegroundWindowTracker();
                    _monitor = new WindowsClipboardMonitor(_dispatcher, OnClipboardCaptured);
                    _monitor.Start();
                }
            }
            else
            {
                _popup?.HidePopup();
                _monitor?.Dispose();
                _monitor = null;
                _foregroundTracker?.Dispose();
                _foregroundTracker = null;
            }
        }

        private void OnSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrEmpty(e.PropertyName)) return;
            switch (e.PropertyName)
            {
                case nameof(Settings.EnableClipboardHistory):
                    _dispatcher.BeginInvoke(new Action(ApplyEnabledState));
                    break;
                case nameof(Settings.ClipboardMaxItems):
                case nameof(Settings.ClipboardRetentionDays):
                case nameof(Settings.ClipboardHonorPrivacyFlags):
                case nameof(Settings.ClipboardExcludedApps):
                    Store.Options = BuildOptions(_settings);
                    break;
            }
        }

        private static ClipboardHistoryOptions BuildOptions(Settings s) => new ClipboardHistoryOptions
        {
            MaxItems = s.ClipboardMaxItems,
            RetentionDays = s.ClipboardRetentionDays,
            HonorWindowsPrivacyFlags = s.ClipboardHonorPrivacyFlags,
            ExcludedApps = ClipboardPrivacyFilter.ParseAppList(s.ClipboardExcludedApps)
        };

        private void OnClipboardCaptured(ClipboardCapture capture)
        {
            if (_disposed || !_settings.EnableClipboardHistory) return;
            try
            {
                Store.AddOrBump(capture);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Clipboard history: could not save captured item: {ex.Message}");
            }
        }

        private void OnStoreChanged(object sender, EventArgs e)
        {
            if (_disposed || _popup == null) return;
            _dispatcher.BeginInvoke(new Action(() => _popup?.RefreshIfVisible()));
        }

        /// <param name="from">The button it opens from: on the status panel's rail, the window opens on the rail's left (3063).</param>
        public void TogglePopup(bool fromHotKey, System.Windows.FrameworkElement from = null)
        {
            if (_disposed || !_settings.EnableClipboardHistory) return;
            _dispatcher.BeginInvoke(new Action(() =>
            {
                if (_disposed) return;
                _foregroundTracker?.CaptureCurrentIfExternal();
                if (_popup == null)
                {
                    _popup = new ClipboardPopupWindow(this);
                }
                if (_popup.IsVisible || Roda.Common.MenuKeyboard.JustClosed(from))
                {
                    _popup.Dismiss();
                }
                else
                {
                    IntPtr target = _foregroundTracker?.LastExternalWindow ?? IntPtr.Zero;
                    bool nearPointer = fromHotKey ? _settings.ClipboardPopupAtPointer : true;
                    _popup.ShowPopup(target, nearPointer, from);
                    if (from != null)
                    {
                        Roda.Common.IconFrame.SetOpen(from, true);
                        DependencyPropertyChangedEventHandler closed = null;
                        closed = (s, e) =>
                        {
                            if (_popup.IsVisible) return;
                            Roda.Common.MenuKeyboard.Closed(from);
                            _popup.IsVisibleChanged -= closed;
                            Roda.Common.IconFrame.SetOpen(from, false);
                        };
                        _popup.IsVisibleChanged += closed;
                    }
                }
            }));
        }

        public (bool Ok, string Error) RestoreEntry(ClipboardEntry entry, bool paste, IntPtr pasteTargetHwnd)
        {
            var (ok, seq, error) = WindowsClipboardWriter.WriteEntry(Store, entry);
            if (!ok) return (false, error);

            if (seq != 0)
            {
                _monitor?.IgnoreSequence(seq);
            }
            Store.Touch(entry.Id);

            if (paste)
            {
                _ = Task.Run(() => ForegroundWindowTracker.RestoreFocusAndPasteAsync(pasteTargetHwnd));
            }
            return (true, "");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _settings.PropertyChanged -= OnSettingsChanged;
            Store.Changed -= OnStoreChanged;

            _monitor?.Dispose();
            _monitor = null;
            _foregroundTracker?.Dispose();
            _foregroundTracker = null;

            if (_popup != null)
            {
                try { _popup.Close(); } catch { }
                _popup = null;
            }
        }
    }
}
