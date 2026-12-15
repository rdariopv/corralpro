using CorralPro.Infrastructure.Persistence;
using Npgsql;

namespace CorralPro.Tests;

public sealed class ConnectionStringNormalizerTests
{
    [Fact]
    public void Normalize_Converts_Neon_Uri_To_Npgsql_With_Ssl_And_ChannelBinding()
    {
        const string neonUri = "postgresql://corral_user:s3cr3t%21@ep-cool-meadow-12345.us-east-2.aws.neon.tech/corralpro?sslmode=require&channel_binding=require";

        var normalized = ConnectionStringNormalizer.Normalize(neonUri);
        var builder = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Equal("ep-cool-meadow-12345.us-east-2.aws.neon.tech", builder.Host);
        Assert.Equal("corralpro", builder.Database);
        Assert.Equal("corral_user", builder.Username);
        Assert.Equal("s3cr3t!", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
        Assert.Equal(ChannelBinding.Require, builder.ChannelBinding);
    }

    [Fact]
    public void Normalize_Preserves_Standard_Npgsql_KeyValue_String()
    {
        const string raw = "Host=localhost;Port=5432;Database=corralpro;Username=app;Password=dev";

        var normalized = ConnectionStringNormalizer.Normalize(raw);

        Assert.Equal(raw, normalized);
    }
}
