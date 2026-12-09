using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace Roda.Infrastructure.DependencyInjection
{
    public abstract class RodaBackgroundService : BackgroundService
    {
        protected Task ServiceStartTask;

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!stoppingToken.IsCancellationRequested)
            {
                ServiceStartTask.Start();
            }

            return ServiceStartTask;
        }
    }
}
