using Npgsql;

namespace CorralPro.Infrastructure.Persistence;

/// <summary>
/// Normalizes PostgreSQL connection strings from either Npgsql key-value syntax or Neon URI syntax
/// (postgresql://user:password@host:port/database?sslmode=require).
/// </summary>
public static class ConnectionStringNormalizer
{
    public static string Normalize(string rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
        {
            throw new InvalidOperationException("Database connection string is not configured.");
        }

        var trimmed = rawConnectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        var uri = new Uri(trimmed);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = username,
            Password = password,
            SslMode = SslMode.Require
        };

        if (!string.IsNullOrWhiteSpace(uri.Query))
        {
            var queryParts = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in queryParts)
            {
                var kv = part.Split('=', 2);
                if (kv.Length != 2) continue;

                var key = kv[0].ToLowerInvariant();
                var value = Uri.UnescapeDataString(kv[1]);

                if (key == "sslmode" && Enum.TryParse<SslMode>(value, true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }
                else if (key == "channel_binding" && Enum.TryParse<ChannelBinding>(value, true, out var channelBinding))
                {
                    builder.ChannelBinding = channelBinding;
                }
            }
        }

        return builder.ConnectionString;
    }
}
