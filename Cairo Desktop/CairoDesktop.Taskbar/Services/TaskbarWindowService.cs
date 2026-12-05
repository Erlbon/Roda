// RodaPE: changed file (Cairo Shell v0.4.434, Apache-2.0); changes marked "RodaPE change".
using CairoDesktop.AppGrabber;
using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.ObjectModel;
using CairoDesktop.Infrastructure.Services;
using CairoDesktop.Taskbar.SupportingClasses;
using ManagedShell.AppBar;
using ManagedShell.WindowsTasks;

namespace CairoDesktop.Taskbar.Services
{
    public class TaskbarWindowService : AppBarWindowService
    {
        private readonly IAppGrabber _appGrabber;
        private readonly IDesktopManager _desktopManager;
        private readonly ICommandService _commandService;

        private bool tasksInitialized;

        public TaskbarWindowService(ICairoApplication cairoApplication,
            AppBarEventService appBarEventService,
            ShellManagerService shellManagerService,
            IWindowManager windowManager,
            IDesktopManager desktopManager, 
            IAppGrabber appGrabber,
            ICommandService commandService,
            Settings settings) 
            : base(cairoApplication, appBarEventService, shellManagerService, windowManager, settings)
        {
            // RodaPE change (2 Dec 2026, card 413): Cairo's old Taskbar is deleted. desktopManager and commandService
            // are kept in the constructor so the DI container resolves services in the same order as before.
            _appGrabber = appGrabber;
            _desktopManager = desktopManager;
            _commandService = commandService;

            EnableMultiMon = _settings.EnableTaskbarMultiMon;
            EnableService = _settings.EnableTaskbar;

            if (EnableService)
            {
                initTasks();
                _shellManager.ExplorerHelper.HideExplorerTaskbar = true;
            }
        }

        protected override void HandleSettingChange(string setting)
        {
            switch (setting)
            {
                case "EnableTaskbar":
                    if (_settings.EnableTaskbar)
                    {
                        initTasks();
                    }
                    _shellManager.ExplorerHelper.HideExplorerTaskbar = _settings.EnableTaskbar;

                    HandleEnableServiceChanged(_settings.EnableTaskbar);
                    break;
                case "EnableTaskbarMultiMon":
                    HandleEnableMultiMonChanged(_settings.EnableTaskbarMultiMon);
                    break;
                case "TaskbarGroupingStyle":
                    _shellManager.Tasks.SetTaskCategoryProvider(getTaskCategoryProvider());
                    break;
            }
        }

        protected override void OpenWindow(AppBarScreen screen)
        {
            // RodaPE change: the RodaPE window bar (RodaBar) in place of Cairo's dock (Erlend, 1 Dec 2026, question 110B).
            // RodaPE change (2 Dec 2026, card 413): Cairo's Taskbar class and its dock parts are deleted (git history keeps them),
            // as is the auto-hide hand-off between bars (only Cairo's Taskbar auto-hid).
            // Roda change (5 Dec 2026, 1621B): no Programs list for RodaBar any more; its pinned programs (card 489) are gone
            CairoAppBarWindow newTaskbar = new RodaBar(_cairoApplication, _shellManager, _windowManager, _settings, screen, _settings.TaskbarMode);
            Windows.Add(newTaskbar);
            newTaskbar.Show();
        }

        public override void Dispose()
        {
            base.Dispose();

            if (EnableService)
            {
                _shellManager.ExplorerHelper.HideExplorerTaskbar = false;
            }
        }

        private void initTasks()
        {
            if (tasksInitialized)
            {
                return;
            }

            _shellManager.Tasks.Initialize(getTaskCategoryProvider(), true);
            tasksInitialized = true;
        }

        private ITaskCategoryProvider getTaskCategoryProvider()
        {
            if (_settings.TaskbarGroupingStyle == 0)
            {
                return new AppGrabberTaskCategoryProvider(_appGrabber, _shellManager);
            }
            else
            {
                return new ApplicationTaskCategoryProvider();
            }
        }
    }
}
