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
        private readonly Settings _settings;

        private readonly bool _forceTour;

        public FirstRunService(IRodaApplication rodaApplication, IAppGrabber appGrabber, ILogger<FirstRunService> logger, IOptionsMonitor<CommandLineOptions> options, Settings settings)
        {
            _appGrabber = appGrabber;
            _rodaApplication = rodaApplication;
            _logger = logger;
            _settings = settings;

            try
            {
                _forceTour = options.CurrentValue.Tour;
            }
            catch (Exception e)
            {
                _logger.LogError($"Unable to read tour command line option: {e.Message}");
            }

            ServiceStartTask = new Task(FirstRun);
        }

        private void FirstRun()
        {
            if (_settings.IsFirstRun || _forceTour)
            {
                _rodaApplication.Dispatch(() =>
                {
                    ShowWelcome();
                });
            }
        }

        private void ShowWelcome()
        {
            Welcome welcome = new Welcome(_rodaApplication, _appGrabber, _settings);
            welcome.Show();
        }
    }
}
