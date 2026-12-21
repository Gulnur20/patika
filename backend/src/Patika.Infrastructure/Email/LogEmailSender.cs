using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Patika.Application.Abstractions;

namespace Patika.Infrastructure.Email;

/// <summary>
/// SMTP ayarı yokken kullanılır: e-posta gönderilmez, günlüğe yazılır. Geliştirmede kod terminalde
/// görünür (LogBodiesWhenNotConfigured); yayında sadece "gönderilmedi" uyarısı çıkar, kod asla.
/// </summary>
public sealed class LogEmailSender(IOptions<EmailOptions> options, ILogger<LogEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (options.Value.LogBodiesWhenNotConfigured)
            logger.LogInformation("📧 E-posta (SMTP ayarı yok, gönderilmedi)\nKonu: {Subject}\n{Body}",
                message.Subject, message.TextBody);
        else
            logger.LogWarning("E-posta gönderilemedi: Email:SmtpHost ve Email:FromAddress ayarlı değil.");
        return Task.CompletedTask;
    }
}
