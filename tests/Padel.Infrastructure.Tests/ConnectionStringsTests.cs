using Npgsql;
using Padel.Infrastructure.Persistence;

namespace Padel.Infrastructure.Tests;

public class ConnectionStringsTests
{
    [Fact]
    public void Npgsql_form_is_left_alone()
    {
        const string form = "Host=db;Database=padel;Username=u;Password=p";
        Assert.Equal(form, ConnectionStrings.Normalize(form));
    }

    [Fact]
    public void Url_form_becomes_npgsql_form()
    {
        var result = new NpgsqlConnectionStringBuilder(
            ConnectionStrings.Normalize("postgresql://app_user:p%40ss%3Aword@ep-cool-123.eu-central-1.aws.neon.tech/padel?sslmode=require&channel_binding=require"));

        Assert.Equal("ep-cool-123.eu-central-1.aws.neon.tech", result.Host);
        Assert.Equal("padel", result.Database);
        Assert.Equal("app_user", result.Username);
        Assert.Equal("p@ss:word", result.Password);
        Assert.Equal(SslMode.Require, result.SslMode);
    }

    [Fact]
    public void Url_form_defaults_to_tls_and_keeps_port()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionStrings.Normalize("postgres://u:p@host:6543/db"));

        Assert.Equal(6543, result.Port);
        Assert.Equal(SslMode.Require, result.SslMode);
    }
}
