using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Patika.Application.Abstractions;

namespace Patika.Infrastructure.Email;

/// <summary>E-postayı SMTP ile gönderir (MailKit). Bağlantı şifreli: 587'de STARTTLS, 465'te doğrudan TLS.</summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress!));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();

        using var client = new SmtpClient { Timeout = 15_000 };
        var security = _options.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(_options.SmtpHost!, _options.SmtpPort, security, ct);
        if (!string.IsNullOrEmpty(_options.SmtpUserName))
            await client.AuthenticateAsync(_options.SmtpUserName, _options.SmtpPassword ?? "", ct);
        await client.SendAsync(new SendRequest(mime), ct);
        await client.DisconnectAsync(quit: true, ct);
    }
}
