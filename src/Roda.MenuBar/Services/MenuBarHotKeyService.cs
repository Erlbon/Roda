using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.DependencyInjection;
using ManagedShell.Common.Helpers;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Roda.MenuBar.Services
{
    public sealed class MenuBarHotKeyService : RodaBackgroundService
    {
        private HotKey rodaMenuHotKey;
        private List<HotKey> programsMenuHotKeys = new List<HotKey>();

        // private LowLevelKeyboardListener keyboardListener; // temporarily removed due to stuck key issue, commented out to prevent warnings

        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly Settings _settings;

        public MenuBarHotKeyService(IRodaApplication rodaApplication, ICommandService commandService, Settings settings)
        {
            _rodaApplication = rodaApplication;
            _settings = settings;
            _settings.PropertyChanged += Settings_PropertyChanged;

            ServiceStartTask = new Task(RegisterHotkeys);
            _commandService = commandService;
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e == null || string.IsNullOrWhiteSpace(e.PropertyName)) return;

            switch (e.PropertyName)
            {
                case nameof(_settings.MenuHotKey):
                    if (_settings.EnableMenuHotKey)
                    {
                        unregisterRodaMenuHotKey();
                        registerRodaMenuHotKey();
                    }

                    break;
                case nameof(_settings.EnableMenuHotKey):
                    if (_settings.EnableMenuHotKey)
                    {
                        registerRodaMenuHotKey();
                    }
                    else
                    {
                        unregisterRodaMenuHotKey();
                    }

                    break;
                case nameof(_settings.EnableProgramsMenu):
                case nameof(_settings.EnableWinKey):
                    if (_settings.EnableWinKey && _settings.EnableProgramsMenu)
                    {
                        registerWinKey();
                    }
                    else
                    {
                        unregisterWinKey();
                    }
                    break;
            }
        }

        private void RegisterHotkeys()
        {
            registerRodaMenuHotKey();
            registerWinKey();
        }

        private void registerRodaMenuHotKey()
        {
            if (!_settings.EnableMenuHotKey)
            {
                return;
            }

            _rodaApplication.Dispatch(() =>
            {
                rodaMenuHotKey = HotKeyManager.RegisterHotKey(_settings.MenuHotKey, OnToggleRodaMenu, Roda.Common.Localization.DisplayString.sKeys_RodaMenu);
                HotKeyStatus.Report(HotKeyStatus.RodaMenu, rodaMenuHotKey); // 1906A: "taken" in the Keys list
            });
        }

        private void registerWinKey()
        {
            // Roda change (3 Dec 2026): RodaShellRole, so the Win key also works in RodaPE
            if (!RodaShellRole.OwnsWinKeys || !_settings.EnableWinKey || !_settings.EnableProgramsMenu)
            {
                return;
            }

            _rodaApplication.Dispatch(() =>
            {
                /*if (keyboardListener == null)
                    keyboardListener = new LowLevelKeyboardListener();

                keyboardListener.OnKeyPressed += keyboardListener_OnKeyPressed;
                keyboardListener.HookKeyboard();*/

                programsMenuHotKeys.Add(new HotKey(Key.LWin, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnToggleProgramsMenu, true, Roda.Common.Localization.DisplayString.sKeys_ProgramsMenu));
                programsMenuHotKeys.Add(new HotKey(Key.RWin, HotKeyModifier.Win | HotKeyModifier.NoRepeat, OnToggleProgramsMenu));
                programsMenuHotKeys.Add(new HotKey(Key.Escape, HotKeyModifier.Ctrl | HotKeyModifier.NoRepeat, OnToggleProgramsMenu, true, Roda.Common.Localization.DisplayString.sKeys_ProgramsMenu));
            });
        }

        private void unregisterRodaMenuHotKey()
        {
            rodaMenuHotKey?.Dispose();
            rodaMenuHotKey = null;
        }

        private void unregisterWinKey()
        {
            foreach (var hotkey in programsMenuHotKeys)
            {
                hotkey.Unregister();
            }

            programsMenuHotKeys.Clear();
        }

        private void OnToggleRodaMenu(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleRodaMenu");
        }

        private void OnToggleProgramsMenu(HotKey obj)
        {
            _commandService.InvokeCommand("ToggleProgramsMenu");
        }
    }
}
