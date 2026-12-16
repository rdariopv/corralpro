using System.Text.Json;

namespace CorralPro.Application.DTOs;

public sealed record SyncBatchItemRequest(
    Guid QueueId,
    string EntityType,
    string Operation,
    JsonElement Payload);

public sealed record SyncBatchRequest(
    string DeviceId,
    IReadOnlyList<SyncBatchItemRequest> Items);

public sealed record SyncBatchItemResultDto(
    Guid QueueId,
    Guid EntityId,
    string Status,
    string? Message = null);

public sealed record SyncBatchResponseDto(
    DateTime ServerTimeUtc,
    IReadOnlyList<SyncBatchItemResultDto> Results);

public sealed record SyncPullResponseDto(
    DateTime ServerTimeUtc,
    FarmBrandingDto Farm,
    IReadOnlyList<object> Paddocks,
    IReadOnlyList<object> Animals,
    IReadOnlyList<object> PaddockMovements,
    IReadOnlyList<object> MilkingRecords,
    IReadOnlyList<object> FeedingRations,
    IReadOnlyList<object> AnimalKardexEvents,
    IReadOnlyList<object> FarmAudits,
    IReadOnlyList<object> FarmEvents);
