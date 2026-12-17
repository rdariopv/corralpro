using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;

namespace CorralPro.Application.Services;

public interface IUsersService
{
    Task<IReadOnlyList<FarmUserDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<FarmUserDto> CreateAsync(CreateFarmUserRequest request, CancellationToken cancellationToken = default);
    Task<FarmUserDto> UpdateAsync(Guid userId, UpdateFarmUserRequest request, CancellationToken cancellationToken = default);
    Task<FarmUserDto> UpdateStatusAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default);
}

public sealed class UsersService(
    ITenantContext tenantContext,
    IRepository<User> userRepository,
    IRepository<FarmRole> roleRepository,
    IAuthLookupRepository authLookupRepository,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork) : IUsersService
{
    public async Task<IReadOnlyList<FarmUserDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var users = await userRepository.ListAsync(null, cancellationToken);
        var roles = (await roleRepository.ListAsync(null, cancellationToken)).ToDictionary(r => r.Id);
        return users
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.FullName)
            .Select(u => MapUser(u, u.FarmRoleId.HasValue && roles.TryGetValue(u.FarmRoleId.Value, out var r) ? r : null))
            .ToList();
    }

    public async Task<FarmUserDto> CreateAsync(CreateFarmUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManagerOrOwner();

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await authLookupRepository.EmailExistsAsync(normalizedEmail, cancellationToken))
        {
            throw new ConflictAppException("Email is already registered in CorralPro.");
        }

        var (farmRole, resolvedRole) = await ResolveFarmRoleAsync(request.FarmRoleId, request.Role, cancellationToken);

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            FarmId = tenantContext.FarmId!.Value,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = resolvedRole,
            FarmRoleId = farmRole?.Id,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        await userRepository.AddAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapUser(user, farmRole);
    }

    public async Task<FarmUserDto> UpdateAsync(Guid userId, UpdateFarmUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManagerOrOwner();

        if (tenantContext.UserId == userId && !request.IsActive)
            throw new BadRequestAppException("You cannot deactivate your own active session user.");

        var user = await userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundAppException("User not found in this farm.");

        var (farmRole, resolvedRole) = await ResolveFarmRoleAsync(request.FarmRoleId, request.Role, cancellationToken);

        user.FullName = request.FullName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        user.Role = resolvedRole;
        user.FarmRoleId = farmRole?.Id ?? user.FarmRoleId;
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapUser(user, farmRole);
    }

    public async Task<FarmUserDto> UpdateStatusAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default)
    {
        EnsureManagerOrOwner();

        if (tenantContext.UserId == userId && !isActive)
            throw new BadRequestAppException("You cannot deactivate your own active session user.");

        var user = await userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundAppException("User not found in this farm.");

        user.IsActive = isActive;
        user.UpdatedAt = DateTime.UtcNow;

        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        FarmRole? farmRole = user.FarmRoleId.HasValue
            ? await roleRepository.GetByIdAsync(user.FarmRoleId.Value, cancellationToken)
            : null;

        return MapUser(user, farmRole);
    }

    private async Task<(FarmRole? RoleEntity, UserRole EnumRole)> ResolveFarmRoleAsync(
        Guid? requestedFarmRoleId,
        UserRole fallbackRole,
        CancellationToken cancellationToken)
    {
        if (requestedFarmRoleId.HasValue)
        {
            var role = await roleRepository.GetByIdAsync(requestedFarmRoleId.Value, cancellationToken)
                ?? throw new BadRequestAppException("Selected farm role does not exist in this farm.");
            if (!role.IsActive)
                throw new BadRequestAppException("Selected farm role is inactive.");
            return (role, DefaultFarmRolesCatalog.MapCodeToUserRole(role.Code, fallbackRole));
        }

        var code = fallbackRole.ToString().ToUpperInvariant();
        var matching = await roleRepository.ListAsync(r => r.Code == code && r.IsActive, cancellationToken);
        return (matching.FirstOrDefault(), fallbackRole);
    }

    private void EnsureManagerOrOwner()
    {
        if (!tenantContext.HasTenant || !tenantContext.UserId.HasValue)
            throw new UnauthorizedAppException("Authenticated farm and user context required.");

        if (!string.Equals(tenantContext.Role, nameof(UserRole.Owner), StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(tenantContext.Role, nameof(UserRole.Manager), StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenAppException("Only farm Owners or Managers can manage employee profiles.");
        }
    }

    private static FarmUserDto MapUser(User u, FarmRole? role) => new(
        u.Id,
        u.FullName,
        u.Email,
        u.Phone,
        u.Role.ToString(),
        u.IsActive,
        u.CreatedAt,
        role?.Id ?? u.FarmRoleId,
        role?.Code ?? u.Role.ToString().ToUpperInvariant(),
        role?.Name ?? u.Role.ToString());
}
