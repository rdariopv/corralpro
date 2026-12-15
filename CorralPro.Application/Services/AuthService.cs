using CorralPro.Application.Common;
using CorralPro.Application.DTOs;
using CorralPro.Application.Interfaces;
using CorralPro.Domain.Entities;
using CorralPro.Domain.Enums;
using MapsterMapper;

namespace CorralPro.Application.Services;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterFarmAsync(RegisterFarmRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
}

public sealed class AuthService(
    IAuthLookupRepository authLookupRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    IMapper mapper) : IAuthService
{
    public async Task<AuthResponseDto> RegisterFarmAsync(RegisterFarmRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await authLookupRepository.EmailExistsAsync(normalizedEmail, cancellationToken))
        {
            throw new ConflictAppException("Email is already registered.");
        }

        var now = DateTime.UtcNow;
        var farmId = Guid.NewGuid();
        var farm = new Farm
        {
            Id = farmId,
            Name = request.FarmName.Trim(),
            Nickname = request.Nickname.Trim(),
            OwnerName = request.OwnerName.Trim(),
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            Timezone = request.Timezone.Trim(),
            TrialEndsAt = now.AddDays(45),
            SubscriptionStatus = SubscriptionStatus.Trial,
            CreatedAt = now,
            UpdatedAt = now
        };

        var owner = new User
        {
            Id = Guid.NewGuid(),
            FarmId = farmId,
            FullName = request.OwnerName.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = UserRole.Owner,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        await authLookupRepository.RegisterFarmAndOwnerAsync(farm, owner, cancellationToken);

        var token = jwtTokenGenerator.GenerateToken(owner.Id, farm.Id, owner.Email, owner.Role.ToString());
        return new AuthResponseDto(
            token,
            new AuthUserDto(owner.Id, owner.FullName, owner.Role.ToString()),
            mapper.Map<FarmBrandingDto>(farm));
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await authLookupRepository.FindActiveUserByEmailAsync(normalizedEmail, cancellationToken);
        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        var farm = await authLookupRepository.GetFarmByIdUnfilteredAsync(user.FarmId, cancellationToken)
            ?? throw new UnauthorizedAppException("Farm associated with this user is unavailable.");

        var token = jwtTokenGenerator.GenerateToken(user.Id, farm.Id, user.Email, user.Role.ToString());
        return new AuthResponseDto(
            token,
            new AuthUserDto(user.Id, user.FullName, user.Role.ToString()),
            mapper.Map<FarmBrandingDto>(farm));
    }
}
