using System.Linq.Expressions;
using CorralPro.Domain.Common;

namespace CorralPro.Application.Interfaces;

public interface IRepository<TEntity> where TEntity : BaseEntity
{
    Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TEntity>> ListAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken cancellationToken = default);
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    void Update(TEntity entity);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenGenerator
{
    string GenerateToken(Guid userId, Guid farmId, string email, string role);
}

public interface IOutboxWriter
{
    Task EnqueueAsync<TPayload>(
        Guid farmId,
        string eventType,
        string costCenterCode,
        string aggregateType,
        Guid aggregateId,
        TPayload data,
        DateTime? occurredAt = null,
        CancellationToken cancellationToken = default);
}
