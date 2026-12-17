using CorralPro.Application.DTOs;
using FluentValidation;

namespace CorralPro.Application.Validators;

public sealed class RegisterFarmRequestValidator : AbstractValidator<RegisterFarmRequest>
{
    public RegisterFarmRequestValidator()
    {
        RuleFor(x => x.FarmName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Nickname).NotEmpty().MaximumLength(60);
        RuleFor(x => x.OwnerName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(160);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
        RuleFor(x => x.Timezone).NotEmpty().MaximumLength(60);
        RuleFor(x => x.CountryCode).NotEmpty().Length(2);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.AllowedRadiusMeters).GreaterThan(0);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class UpdateFarmBrandingRequestValidator : AbstractValidator<UpdateFarmBrandingRequest>
{
    public UpdateFarmBrandingRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Nickname).NotEmpty().MaximumLength(60);
        RuleFor(x => x.LogoUrl).MaximumLength(500);
        RuleFor(x => x.CountryCode).Length(2).When(x => !string.IsNullOrWhiteSpace(x.CountryCode));
        RuleFor(x => x.TimeZone).MaximumLength(60);
        RuleFor(x => x.Phone).MaximumLength(30);
    }
}

public sealed class CreateFarmUserRequestValidator : AbstractValidator<CreateFarmUserRequest>
{
    public CreateFarmUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(160);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100);
        RuleFor(x => x.Role).IsInEnum();
    }
}

public sealed class UpdateFarmUserRequestValidator : AbstractValidator<UpdateFarmUserRequest>
{
    public UpdateFarmUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Phone).MaximumLength(30);
        RuleFor(x => x.Role).IsInEnum();
    }
}
