using CorralPro.Application.Common;
using CorralPro.Application.Interfaces;
using CorralPro.Application.Services;
using CorralPro.Infrastructure.Outbox;
using CorralPro.Infrastructure.Persistence;
using CorralPro.Infrastructure.Repositories;
using CorralPro.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CorralPro.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var rawConnectionString = configuration["DATABASE_URL"]
            ?? configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            var env = configuration["ASPNETCORE_ENVIRONMENT"] ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
            if (!string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "DATABASE_URL (or ConnectionStrings:DefaultConnection) environment variable is required outside Development.");
            }

            rawConnectionString = "Host=localhost;Port=5432;Database=corralpro;Username=corralpro_app;Password=dev_only";
        }
        var connectionString = ConnectionStringNormalizer.Normalize(rawConnectionString);

        services.AddScoped<TenantConnectionInterceptor>();

        services.AddDbContext<CorralDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(CorralDbContext).Assembly.FullName);
                npgsql.EnableRetryOnFailure(3);
            });
            options.AddInterceptors(sp.GetRequiredService<TenantConnectionInterceptor>());
        });

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CorralDbContext>());
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IAuthLookupRepository, AuthLookupRepository>();
        services.AddScoped<IAnimalQueryRepository, AnimalQueryRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<IAdminLicenseRepository, AdminLicenseRepository>();
        services.AddScoped<ISystemSettingsRepository, SystemSettingsRepository>();

        services.AddSingleton<ISystemSettingsCache, InMemorySystemSettingsCache>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IErpEventDispatcher, LoggingErpEventDispatcher>();

        var whatsAppOptions = new SupportWhatsAppOptions
        {
            Phone = configuration["SupportWhatsApp:Phone"] ?? "59169663125",
            DefaultPlanPriceBob = decimal.TryParse(configuration["SupportWhatsApp:DefaultPlanPriceBob"], out var bob) ? bob : 100m
        };
        services.AddSingleton(whatsAppOptions);

        services.AddScoped<ISystemSettingsService, SystemSettingsService>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUsersService, UsersService>();
        services.AddScoped<IFarmRolesService, FarmRolesService>();
        services.AddScoped<IFarmService, FarmService>();
        services.AddScoped<IAdminLicensesService, AdminLicensesService>();
        services.AddScoped<ISuperAdminService, SuperAdminService>();
        services.AddScoped<ISyncService, SyncService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAnimalsService, AnimalsService>();
        services.AddScoped<IAnimalTypesService, AnimalTypesService>();
        services.AddScoped<IFarmEventsService, FarmEventsService>();
        services.AddScoped<IPaddocksService, PaddocksService>();
        services.AddScoped<IMilkingService, MilkingService>();
        services.AddScoped<IFeedingService, FeedingService>();
        services.AddScoped<IAuditsService, AuditsService>();
        services.AddScoped<IPaymentsService, PaymentsService>();

        services.AddHostedService<OutboxProcessorWorker>();

        return services;
    }
}
