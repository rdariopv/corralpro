using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IFarmRolesService
{
    Task<IReadOnlyList<FarmRoleDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<FarmRoleDto> CreateAsync(CreateFarmRoleRequest request, CancellationToken cancellationToken = default);
    Task<FarmRoleDto> UpdateAsync(Guid roleId, UpdateFarmRoleRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid roleId, CancellationToken cancellationToken = default);
}

public sealed class FarmRolesService(
    ITenantContext tenantContext,
    IRepository<FarmRole> roleRepository,
    IRepository<User> userRepository,
    IUnitOfWork unitOfWork) : IFarmRolesService
{
    public async Task<IReadOnlyList<FarmRoleDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var roles = await roleRepository.ListAsync(null, cancellationToken);
        return roles
            .OrderByDescending(r => r.IsSystemDefault)
            .ThenBy(r => r.Name)
            .Select(MapRole)
            .ToList();
    }

    public async Task<FarmRoleDto> CreateAsync(CreateFarmRoleRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCanManageRoles();

        if (string.IsNullOrWhiteSpace(request.Code))
            throw new BadRequestAppException("Role code is required.");
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new BadRequestAppException("Role name is required.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant().Replace(' ', '_');
        var existing = await roleRepository.ListAsync(r => r.Code == normalizedCode, cancellationToken);
        if (existing.Count > 0)
            throw new ConflictAppException($"Role code '{normalizedCode}' already exists in this farm.");

        var now = DateTime.UtcNow;
        var role = new FarmRole
        {
            Id = Guid.NewGuid(),
            FarmId = tenantContext.FarmId!.Value,
            Code = normalizedCode,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            PermissionsJson = DefaultFarmRolesCatalog.Serialize(request.Permissions),
            IsSystemDefault = false,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        await roleRepository.AddAsync(role, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapRole(role);
    }

    public async Task<FarmRoleDto> UpdateAsync(Guid roleId, UpdateFarmRoleRequest request, CancellationToken cancellationToken = default)
    {
        EnsureCanManageRoles();

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new BadRequestAppException("Role name is required.");

        var role = await roleRepository.GetByIdAsync(roleId, cancellationToken)
            ?? throw new NotFoundAppException("Farm role not found.");

        if (role.Code == "OWNER" && !request.IsActive)
            throw new BadRequestAppException("The system OWNER role cannot be deactivated.");

        role.Name = request.Name.Trim();
        role.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        role.PermissionsJson = DefaultFarmRolesCatalog.Serialize(request.Permissions);
        role.IsActive = request.IsActive;
        role.UpdatedAt = DateTime.UtcNow;

        roleRepository.Update(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapRole(role);
    }

    public async Task DeleteAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        EnsureCanManageRoles();

        var role = await roleRepository.GetByIdAsync(roleId, cancellationToken)
            ?? throw new NotFoundAppException("Farm role not found.");

        if (role.Code == "OWNER")
            throw new ConflictAppException("The system OWNER role cannot be deleted.");

        var assignedActiveUsers = await userRepository.ListAsync(
            u => u.FarmRoleId == roleId && u.IsActive,
            cancellationToken);

        if (assignedActiveUsers.Count > 0)
            throw new ConflictAppException($"Cannot delete role '{role.Name}' because {assignedActiveUsers.Count} active user(s) are assigned to it.");

        role.IsActive = false;
        role.UpdatedAt = DateTime.UtcNow;
        roleRepository.Update(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private void EnsureCanManageRoles()
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");

        if (!string.Equals(tenantContext.Role, nameof(UserRole.Owner), StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(tenantContext.Role, nameof(UserRole.Manager), StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenAppException("Only farm Owners or Managers can configure farm roles.");
        }
    }

    internal static FarmRoleDto MapRole(FarmRole r) => new(
        r.Id,
        r.Code,
        r.Name,
        r.Description,
        DefaultFarmRolesCatalog.Parse(r.PermissionsJson),
        r.IsSystemDefault,
        r.IsActive,
        r.UpdatedAt);
}
