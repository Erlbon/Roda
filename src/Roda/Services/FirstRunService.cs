using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Infrastructure.DependencyInjection;
using Roda.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading.Tasks;

namespace Roda.Services
{
    class FirstRunService : RodaBackgroundService
    {
        private readonly IAppGrabber _appGrabber;
        private readonly IRodaApplication _rodaApplication;
        private readonly ILogger<FirstRunService> _logger;
        private readonly IThemeService _themeService;
        private readonly Settings _settings;

        private readonly bool _forceTour;
        private readonly bool _forceSetup;

        public FirstRunService(IRodaApplication rodaApplication, IAppGrabber appGrabber, ILogger<FirstRunService> logger, IOptionsMonitor<CommandLineOptions> options, IThemeService themeService, Settings settings)
        {
            _appGrabber = appGrabber;
            _rodaApplication = rodaApplication;
            _logger = logger;
            _themeService = themeService;
            _settings = settings;

            try
            {
                _forceTour = options.CurrentValue.Tour;
                _forceSetup = options.CurrentValue.Setup;
            }
            catch (Exception e)
            {
                _logger.LogError($"Unable to read tour command line option: {e.Message}");
            }

            ServiceStartTask = new Task(FirstRun);
        }

        private void FirstRun()
        {
            // Roda change (6 Dec 2026, 2010 2012): the first run shows the "Set up Roda" page; "-tour" (and the Roda
            // menu's "What is where...") shows "What is where". RodaPE has no first run (Ianitor writes IsFirstRun false).
            if (_settings.IsFirstRun || _forceSetup)
            {
                _rodaApplication.Dispatch(ShowWelcome);
            }
            else if (_forceTour)
            {
                _rodaApplication.Dispatch(() => WhatIsWhere.ShowOne(_settings));
            }
        }

        private void ShowWelcome()
        {
            Welcome welcome = new Welcome(_rodaApplication, _appGrabber, _themeService, _settings);
            welcome.Show();
        }
    }
}
