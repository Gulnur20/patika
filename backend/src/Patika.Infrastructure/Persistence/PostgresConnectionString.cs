using Npgsql;

namespace Patika.Infrastructure.Persistence;

/// <summary>
/// Bulut veritabanları (Neon, Render, Railway...) bağlantı bilgisini adres biçiminde verir:
/// <c>postgresql://kullanici:sifre@sunucu:5432/veritabani?sslmode=require</c>.
/// Npgsql ise <c>Host=...;Username=...</c> biçimini bekler. Bu sınıf ikisini de kabul eder.
/// </summary>
public static class PostgresConnectionString
{
    public static string Normalize(string value)
    {
        value = value.Trim();
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return value; // zaten Npgsql biçiminde

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
            throw new FormatException("Veritabanı adresi okunamadı. Beklenen: postgresql://kullanici:sifre@sunucu/veritabani");

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))
        };

        // Kullanıcı adı ve şifrede özel karakterler %40 gibi kodlanmış olabilir.
        var userInfo = uri.UserInfo.Split(':', 2);
        if (userInfo[0].Length > 0) builder.Username = Uri.UnescapeDataString(userInfo[0]);
        if (userInfo.Length == 2) builder.Password = Uri.UnescapeDataString(userInfo[1]);

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            var val = parts.Length == 2 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "";

            // Adres biçimindeki adlar (libpq) Npgsql'de farklı yazılıyor.
            var npgsqlKey = key.ToLowerInvariant() switch
            {
                "sslmode" => "SSL Mode",
                "channel_binding" => "Channel Binding",
                "connect_timeout" => "Timeout",
                "application_name" => "Application Name",
                _ => key
            };
            try
            {
                builder[npgsqlKey] = val;
            }
            catch (ArgumentException)
            {
                throw new FormatException($"Veritabanı adresindeki '{key}' ayarı tanınmadı.");
            }
        }

        return builder.ConnectionString;
    }
}
