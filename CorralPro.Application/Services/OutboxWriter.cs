using System.Text.Json;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public sealed class OutboxWriter(IRepository<IntegrationEvent> integrationEventRepository) : IOutboxWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task EnqueueAsync<TPayload>(
        Guid farmId,
        string eventType,
        string costCenterCode,
        string aggregateType,
        Guid aggregateId,
        TPayload data,
        DateTime? occurredAt = null,
        CancellationToken cancellationToken = default)
    {
        var eventId = Guid.NewGuid();
        var timestamp = occurredAt ?? DateTime.UtcNow;

        var envelope = new
        {
            eventId,
            eventType,
            eventVersion = "v1",
            farmId,
            costCenterCode,
            occurredAt = timestamp,
            data
        };

        var integrationEvent = new IntegrationEvent
        {
            Id = eventId,
            FarmId = farmId,
            EventType = eventType,
            EventVersion = "v1",
            CostCenterCode = costCenterCode,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            Payload = JsonSerializer.Serialize(envelope, JsonOptions),
            Status = IntegrationEventStatus.Pending,
            OccurredAt = timestamp
        };

        await integrationEventRepository.AddAsync(integrationEvent, cancellationToken);
    }
}
