using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Interfaces;

/// <summary>
/// Provides cross-tenant or unfiltered lookup queries strictly required for authentication
/// and background Outbox processing.
/// </summary>
public interface IAuthLookupRepository
{
    Task<User?> FindActiveUserByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<Farm?> GetFarmByIdUnfilteredAsync(Guid farmId, CancellationToken cancellationToken = default);
    Task<FarmRole?> GetFarmRoleByIdUnfilteredAsync(Guid farmRoleId, CancellationToken cancellationToken = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default);
    Task RegisterFarmAndOwnerAsync(
        Farm farm,
        User owner,
        IReadOnlyList<FarmRole>? defaultRoles = null,
        CancellationToken cancellationToken = default);
}

public interface IAnimalQueryRepository
{
    Task<IReadOnlyList<Animal>> SearchAsync(
        string? search,
        AnimalStage? stage,
        Guid? paddockId,
        AnimalStatus? status,
        CancellationToken cancellationToken = default);
}

public interface IOutboxRepository
{
    Task<IReadOnlyList<IntegrationEvent>> GetPendingBatchAsync(int batchSize, CancellationToken cancellationToken = default);
    Task SaveBatchChangesAsync(CancellationToken cancellationToken = default);
}

public interface IAdminLicenseRepository
{
    Task<IReadOnlyList<Farm>> ListAllFarmsUnfilteredAsync(CancellationToken cancellationToken = default);
    Task<Farm?> GetFarmByIdUnfilteredAsync(Guid farmId, CancellationToken cancellationToken = default);
    Task ConfirmPaymentTransactionAsync(
        Farm farm,
        SubscriptionPayment payment,
        IntegrationEvent auditOutboxEvent,
        CancellationToken cancellationToken = default);
}
