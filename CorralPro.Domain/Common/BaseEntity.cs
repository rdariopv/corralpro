namespace CorralPro.Domain.Common;

/// <summary>
/// Marks an entity as isolated per farm (multi-tenant root).
/// </summary>
public interface ITenantEntity
{
    Guid FarmId { get; set; }
}

/// <summary>
/// Base class for all domain entities with UUID primary keys and UTC audit timestamps.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Base class for multi-tenant entities with soft-delete support.
/// </summary>
public abstract class TenantSoftDeleteEntity : BaseEntity, ITenantEntity
{
    public Guid FarmId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
}
