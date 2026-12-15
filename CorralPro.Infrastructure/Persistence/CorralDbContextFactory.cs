using System.Text.Json;
using CorralPro.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CorralPro.Infrastructure.Persistence;

/// <summary>
/// Enables EF Core CLI migrations reading DATABASE_URL or CorralPro.Api User Secrets without booting the API host.
/// </summary>
public sealed class CorralDbContextFactory : IDesignTimeDbContextFactory<CorralDbContext>
{
    private const string ApiUserSecretsId = "d1c3bb73-97db-415c-ae80-8892cf927884";

    public CorralDbContext CreateDbContext(string[] args)
    {
        var rawConnectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? TryReadFromUserSecrets()
            ?? "Host=localhost;Port=5432;Database=corralpro;Username=corralpro_owner;Password=design_time_only";

        var connectionString = ConnectionStringNormalizer.Normalize(rawConnectionString);

        var optionsBuilder = new DbContextOptionsBuilder<CorralDbContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsql =>
            npgsql.MigrationsAssembly(typeof(CorralDbContext).Assembly.FullName));

        return new CorralDbContext(optionsBuilder.Options, new DesignTimeTenantContext());
    }

    private static string? TryReadFromUserSecrets()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData)) return null;

        var secretsPath = Path.Combine(appData, "Microsoft", "UserSecrets", ApiUserSecretsId, "secrets.json");
        if (!File.Exists(secretsPath)) return null;

        using var stream = File.OpenRead(secretsPath);
        using var doc = JsonDocument.Parse(stream);

        if (doc.RootElement.TryGetProperty("ConnectionStrings:DefaultConnection", out var flatConn))
            return flatConn.GetString();

        if (doc.RootElement.TryGetProperty("ConnectionStrings", out var connSection) &&
            connSection.TryGetProperty("DefaultConnection", out var nestedConn))
            return nestedConn.GetString();

        if (doc.RootElement.TryGetProperty("DATABASE_URL", out var dbUrl))
            return dbUrl.GetString();

        return null;
    }

    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public Guid? FarmId => null;
        public Guid? UserId => null;
        public string? Role => null;
        public bool HasTenant => false;
    }
}
