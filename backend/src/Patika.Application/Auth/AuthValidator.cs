using System.Text.RegularExpressions;
using Patika.Application.Common;

namespace Patika.Application.Auth;

public static partial class AuthValidator
{
    public const int MinPasswordLength = 8;

    /// <summary>Sistemin kendi kullandığı adlar: OSM'den aktarılan rotaların sahibi gibi.</summary>
    private static readonly HashSet<string> ReservedUserNames =
        new([Osm.OsmTrailImporter.OwnerUserName], StringComparer.OrdinalIgnoreCase);

    // Harf, rakam, nokta ve alt çizgi; 3-30 karakter. (Türkçe harfler de olur: "gülnur")
    [GeneratedRegex(@"^[\p{L}\p{Nd}._]{3,30}$")]
    private static partial Regex UserNamePattern();

    // Basit ama yeterli: "bir@şey.uzantı". Asıl doğrulama ileride e-posta onayıyla yapılır.
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();

    public static Dictionary<string, string[]> Validate(RegisterRequest r)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(r.UserName) || !UserNamePattern().IsMatch(r.UserName.Trim()))
            errors["userName"] = [Lang.Pick("Kullanıcı adı 3-30 karakter olmalı; sadece harf, rakam, nokta ve alt çizgi içerebilir.", "Username must be 3-30 characters: letters, digits, dots and underscores only.")];
        else if (ReservedUserNames.Contains(r.UserName.Trim()))
            errors["userName"] = [Lang.Pick("Bu kullanıcı adı kullanılamaz.", "This username cannot be used.")];

        if (string.IsNullOrWhiteSpace(r.Email) || r.Email.Trim().Length > 256 || !EmailPattern().IsMatch(r.Email.Trim()))
            errors["email"] = [Lang.Pick("Geçerli bir e-posta adresi gir.", "Enter a valid email address.")];

        if (string.IsNullOrEmpty(r.Password) || r.Password.Length < MinPasswordLength)
            errors["password"] = [Lang.Pick($"Şifre en az {MinPasswordLength} karakter olmalı.", $"Password must be at least {MinPasswordLength} characters.")];
        else if (r.Password.Length > 128)
            errors["password"] = [Lang.Pick("Şifre en fazla 128 karakter olabilir.", "Password can be at most 128 characters.")];

        return errors;
    }

    public static Dictionary<string, string[]> Validate(LoginRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Login)) errors["login"] = [Lang.Pick("Kullanıcı adı ya da e-posta gir.", "Enter your username or email.")];
        if (string.IsNullOrEmpty(r.Password)) errors["password"] = [Lang.Pick("Şifre gir.", "Enter your password.")];
        return errors;
    }
}
