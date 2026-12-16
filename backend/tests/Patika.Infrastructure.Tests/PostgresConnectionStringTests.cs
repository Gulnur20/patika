using Npgsql;
using Patika.Infrastructure.Persistence;

namespace Patika.Infrastructure.Tests;

public class PostgresConnectionStringTests
{
    [Fact]
    public void Npgsql_bicimi_oldugu_gibi_kalir()
    {
        const string cs = "Host=db;Port=5432;Database=patikadb;Username=patika;Password=x";
        Assert.Equal(cs, PostgresConnectionString.Normalize(cs));
    }

    [Fact]
    public void Bulut_adresi_npgsql_bicimine_cevrilir()
    {
        var cs = new NpgsqlConnectionStringBuilder(PostgresConnectionString.Normalize(
            "postgresql://patika:s%40fre%3Ak@ep-yesil-dag.eu-central-1.aws.neon.tech/patikadb?sslmode=require&channel_binding=require"));

        Assert.Equal("ep-yesil-dag.eu-central-1.aws.neon.tech", cs.Host);
        Assert.Equal(5432, cs.Port); // adreste port yoksa varsayılan
        Assert.Equal("patikadb", cs.Database);
        Assert.Equal("patika", cs.Username);
        Assert.Equal("s@fre:k", cs.Password); // %40 → @, %3A → :
        Assert.Equal(SslMode.Require, cs.SslMode);
        Assert.Equal(ChannelBinding.Require, cs.ChannelBinding);
    }

    [Fact]
    public void Port_ve_postgres_on_eki_desteklenir()
    {
        var cs = new NpgsqlConnectionStringBuilder(PostgresConnectionString.Normalize("postgres://u:p@localhost:6543/db"));

        Assert.Equal("localhost", cs.Host);
        Assert.Equal(6543, cs.Port);
        Assert.Equal("db", cs.Database);
    }

    [Theory]
    [InlineData("postgresql://")]
    [InlineData("postgresql://u:p@sunucu/db?bilinmeyen_ayar=1")]
    public void Hatali_adres_anlasilir_hata_verir(string value) =>
        Assert.Throws<FormatException>(() => PostgresConnectionString.Normalize(value));
}
