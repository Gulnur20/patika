using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Patika.Application.Abstractions;

namespace Patika.Api.Tests;

/// <summary>E-postaları göndermek yerine saklar.</summary>
public sealed partial class TestEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> To(string address) =>
        _sent.Where(m => string.Equals(m.To, address, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>Bu adrese gönderilen son e-postadaki 6 haneli kod.</summary>
    public string LastCodeFor(string address) => SixDigits().Match(To(address)[^1].Subject).Value;

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex SixDigits();
}
