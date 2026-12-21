using System.Security.Cryptography;
using System.Text;
using Patika.Application.Abstractions;
using Patika.Application.Common;
using Patika.Domain.Entities;

namespace Patika.Application.Auth;

/// <summary>Kod istenince ne oldu: gönderildi ya da yenisi için biraz beklemek gerekiyor.</summary>
public sealed record IssueCodeResult(bool Sent, int RetryAfterSeconds)
{
    public static readonly IssueCodeResult Ok = new(true, 0);
    public static IssueCodeResult TooSoon(int seconds) => new(false, seconds);
}

/// <summary>
/// E-postayla gönderilen 6 haneli tek kullanımlık kodlar: üretme, gönderme ve doğrulama.
/// 6 hane = 1 milyon ihtimal; 5 yanlış denemede kod iptal olduğu için tahminle bulunamaz.
/// </summary>
public sealed class EmailCodeService(IEmailCodeRepository codes, IEmailSender email, TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>Aynı kişiye art arda e-posta yağdırılamasın: yeni kod için en az bu kadar beklenir.</summary>
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    public const int MaxFailedAttempts = 5;
    public const int CodeLength = 6;

    public async Task<IssueCodeResult> IssueAsync(User user, EmailCodePurpose purpose, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (await codes.GetAsync(user.Id, purpose, ct) is { } existing && now - existing.CreatedAt < ResendCooldown)
            return IssueCodeResult.TooSoon((int)Math.Ceiling((ResendCooldown - (now - existing.CreatedAt)).TotalSeconds));

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        await codes.SaveAsync(new EmailCode
        {
            UserId = user.Id,
            Purpose = purpose,
            CodeHash = Hash(user.Id, purpose, code),
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
            FailedAttempts = 0
        }, ct);

        try
        {
            await email.SendAsync(EmailTemplates.Code(user, purpose, code), ct);
        }
        catch
        {
            // Gönderilemeyen kod geçerli kalmasın; bekleme süresi de işlemesin, hemen tekrar denenebilsin.
            await codes.DeleteAsync(user.Id, purpose, CancellationToken.None);
            throw;
        }
        return IssueCodeResult.Ok;
    }

    /// <summary>Kod doğruysa siler (bir daha kullanılamaz) ve true döner. Yanlışsa deneme sayısını artırır.</summary>
    public async Task<bool> ConsumeAsync(Guid userId, EmailCodePurpose purpose, string? code, CancellationToken ct = default)
    {
        var saved = await codes.GetAsync(userId, purpose, ct);
        if (saved is null) return false;

        if (saved.ExpiresAt <= clock.GetUtcNow().UtcDateTime || saved.FailedAttempts >= MaxFailedAttempts)
        {
            await codes.DeleteAsync(userId, purpose, ct);
            return false;
        }

        var normalized = Normalize(code);
        var expected = Convert.FromHexString(saved.CodeHash);
        var actual = Convert.FromHexString(Hash(userId, purpose, normalized));
        // Sabit süreli karşılaştırma: cevabın ne kadar sürdüğünden kaç hanenin doğru olduğu anlaşılmasın.
        if (normalized.Length != CodeLength || !CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            await codes.IncrementFailedAttemptsAsync(userId, purpose, ct);
            return false;
        }

        // Aynı anda iki istek doğru kodu gönderirse sadece silmeyi başaran kazanır.
        return await codes.DeleteAsync(userId, purpose, ct);
    }

    /// <summary>"123 456" ya da "123-456" yazılsa da olur.</summary>
    private static string Normalize(string? code) =>
        new((code ?? "").Where(char.IsAsciiDigit).ToArray());

    /// <summary>Kullanıcı ve amaçla birlikte özetlenir: aynı kod başka hesapta ya da başka amaçla geçmez.</summary>
    private static string Hash(Guid userId, EmailCodePurpose purpose, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{(int)purpose}:{code}")));
}

/// <summary>Kod e-postasının metni, isteğin diline göre.</summary>
public static class EmailTemplates
{
    public static EmailMessage Code(User user, EmailCodePurpose purpose, string code)
    {
        var minutes = (int)EmailCodeService.Lifetime.TotalMinutes;
        var isReset = purpose == EmailCodePurpose.ResetPassword;

        var subject = isReset
            ? Lang.Pick($"Patika şifre sıfırlama kodun: {code}", $"Your Patika password reset code: {code}")
            : Lang.Pick($"Patika doğrulama kodun: {code}", $"Your Patika verification code: {code}");
        var intro = isReset
            ? Lang.Pick("Şifreni sıfırlamak için uygulamaya bu kodu yaz:", "Enter this code in the app to reset your password:")
            : Lang.Pick("E-posta adresini doğrulamak için uygulamaya bu kodu yaz:", "Enter this code in the app to verify your email address:");
        var greeting = Lang.Pick($"Merhaba {user.UserName},", $"Hi {user.UserName},");
        var expiry = Lang.Pick($"Kod {minutes} dakika geçerli.", $"The code is valid for {minutes} minutes.");
        var ignore = isReset
            ? Lang.Pick("Bunu sen istemediysen bu e-postayı yok say; şifren değişmez.",
                "If you didn't ask for this, ignore this email; your password won't change.")
            : Lang.Pick("Patika'da hesap açmadıysan bu e-postayı yok sayabilirsin.",
                "If you didn't sign up for Patika, you can ignore this email.");

        var text = $"{greeting}\n\n{intro}\n\n    {code}\n\n{expiry}\n{ignore}\n\nPatika 🥾";

        // Kullanıcı adı HTML'e kaçışlanarak yazılır (adında < > olamaz ama yine de).
        var name = System.Net.WebUtility.HtmlEncode(greeting);
        var html = $"""
            <!DOCTYPE html>
            <html><body style="font-family:Arial,sans-serif;color:#1f2a1f;max-width:480px;margin:0 auto;padding:24px">
            <p>{name}</p>
            <p>{intro}</p>
            <p style="font-size:32px;font-weight:bold;letter-spacing:8px;background:#eef5ee;border-radius:8px;padding:16px;text-align:center">{code}</p>
            <p>{expiry}</p>
            <p style="color:#667066;font-size:13px">{ignore}</p>
            <p>Patika 🥾</p>
            </body></html>
            """;

        return new EmailMessage(user.Email, subject, text, html);
    }
}
