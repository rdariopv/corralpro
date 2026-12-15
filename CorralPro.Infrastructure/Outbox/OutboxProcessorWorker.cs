using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CorralPro.Infrastructure.Outbox;

public interface IErpEventDispatcher
{
    Task DispatchAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken = default);
}

public sealed class LoggingErpEventDispatcher(ILogger<LoggingErpEventDispatcher> logger) : IErpEventDispatcher
{
    public Task DispatchAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Outbox dispatched ERP event {EventId} ({EventType} v{Version}) for Farm {FarmId} CostCenter {CostCenterCode}",
            integrationEvent.Id,
            integrationEvent.EventType,
            integrationEvent.EventVersion,
            integrationEvent.FarmId,
            integrationEvent.CostCenterCode);
        return Task.CompletedTask;
    }
}

public sealed class OutboxProcessorWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxProcessorWorker> logger) : BackgroundService
{
    private const int BatchSize = 25;
    private const int MaxRetries = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "OutboxProcessorWorker cycle failed; retrying after delay.");
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }

    public async Task<int> ProcessBatchOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var outboxRepo = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IErpEventDispatcher>();

        var pending = await outboxRepo.GetPendingBatchAsync(BatchSize, cancellationToken);
        if (pending.Count == 0)
        {
            return 0;
        }

        var processedCount = 0;
        foreach (var evt in pending)
        {
            try
            {
                await dispatcher.DispatchAsync(evt, cancellationToken);
                evt.Status = IntegrationEventStatus.Published;
                evt.PublishedAt = DateTime.UtcNow;
                evt.LastError = null;
                processedCount++;
            }
            catch (Exception ex)
            {
                evt.RetryCount++;
                evt.LastError = ex.Message;
                if (evt.RetryCount >= MaxRetries)
                {
                    evt.Status = IntegrationEventStatus.Failed;
                }
            }
        }

        await outboxRepo.SaveBatchChangesAsync(cancellationToken);
        return processedCount;
    }
}
