using EngineeringProducts.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Jobs.Application;

public sealed class PlatformJobWorker(
    IPlatformJobQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<PlatformJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var recovery = RecoverPendingJobsAsync(stoppingToken);
        await foreach (var jobId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<PlatformJobProcessor>();
                await processor.ProcessAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unhandled platform job processor failure for {JobId}", jobId);
            }
        }
        await recovery;
    }

    private async Task RecoverPendingJobsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var pending = await db.Jobs.AsNoTracking().Where(x => x.Status == "pending")
            .OrderBy(x => x.CreatedAtUtc).Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var id in pending)
            await queue.EnqueueAsync(id, cancellationToken);
    }
}