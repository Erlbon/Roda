// Roda addition (new file, 7 Dec 2026, 2142A, 2143D). Licensed under the Apache License 2.0.
// Opens the AI screen's secondary bar on that screen only, and closes it when the AI desktop stops or the screen goes.
// Registered after the menu bar's service, so the bar takes its place under the menu bar.

using ManagedShell.AppBar;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using Roda.Infrastructure.Services;
using System;
using System.Linq;

namespace Roda.AiDesktop
{
    public sealed class AiDesktopBarService : AppBarWindowService
    {
        public AiDesktopBarService(IRodaApplication app, AppBarEventService appBarEventService, ShellManagerService shellManagerService, IWindowManager windowManager, Settings settings)
            : base(app, appBarEventService, shellManagerService, windowManager, settings)
        {
            EnableService = true;
            EnableMultiMon = true;
            AiDesktopHost.Start(settings);
            AiDesktopHost.Instance.Changed += OnAiDesktopChanged;
        }

        private static bool IsAiScreen(AppBarScreen screen) =>
            screen != null && string.Equals(screen.DeviceName, AiDesktopHost.Instance?.ScreenDevice, StringComparison.OrdinalIgnoreCase);

        protected override bool WantsScreen(AppBarScreen screen) =>
            IsAiScreen(screen) && !Windows.Any(w => w.Screen?.DeviceName == screen.DeviceName);

        protected override bool HasWindowsPerScreen => true;

        private void OnAiDesktopChanged()
        {
            foreach (RodaAppBarWindow w in Windows.ToList())
            {
                if (!IsAiScreen(w.Screen)) CloseScreenWindow(w.Screen?.DeviceName);
            }
            foreach (AppBarScreen screen in _windowManager.ScreenState) HandleScreenAdded(screen);
        }

        protected override void OpenWindow(AppBarScreen screen)
        {
            var bar = new AiDesktopBar(_rodaApplication, _shellManager, _windowManager, screen, AiDesktopHost.Instance);
            Windows.Add(bar);
            bar.Show();
        }

        protected override void HandleSettingChange(string setting) { }

        public override void Dispose()
        {
            if (AiDesktopHost.Instance != null) AiDesktopHost.Instance.Changed -= OnAiDesktopChanged;
            base.Dispose();
        }
    }
}
