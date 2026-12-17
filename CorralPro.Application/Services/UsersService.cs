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
    IAuthLookupRepository authLookupRepository,
    IPasswordHasher passwordHasher,
    IUnitOfWork unitOfWork) : IUsersService
{
    public async Task<IReadOnlyList<FarmUserDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!tenantContext.HasTenant)
            throw new UnauthorizedAppException("Authenticated farm context required.");

        var users = await userRepository.ListAsync(null, cancellationToken);
        return users
            .OrderByDescending(u => u.IsActive)
            .ThenBy(u => u.FullName)
            .Select(MapUser)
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

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            FarmId = tenantContext.FarmId!.Value,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = request.Role,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        await userRepository.AddAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapUser(user);
    }

    public async Task<FarmUserDto> UpdateAsync(Guid userId, UpdateFarmUserRequest request, CancellationToken cancellationToken = default)
    {
        EnsureManagerOrOwner();

        if (tenantContext.UserId == userId && !request.IsActive)
            throw new BadRequestAppException("You cannot deactivate your own active session user.");

        var user = await userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundAppException("User not found in this farm.");

        user.FullName = request.FullName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        userRepository.Update(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return MapUser(user);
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

        return MapUser(user);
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

    private static FarmUserDto MapUser(User u) => new(
        u.Id, u.FullName, u.Email, u.Phone, u.Role.ToString(), u.IsActive, u.CreatedAt);
}
