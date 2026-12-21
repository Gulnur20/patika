using Patika.Application.Abstractions;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

/// <summary>Kodları bellekte tutan sahte depo.</summary>
internal sealed class InMemoryEmailCodes : IEmailCodeRepository
{
    public Dictionary<(Guid, EmailCodePurpose), EmailCode> All { get; } = [];

    public Task<EmailCode?> GetAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default) =>
        Task.FromResult(All.TryGetValue((userId, purpose), out var c) ? c : null);

    public Task SaveAsync(EmailCode code, CancellationToken ct = default)
    {
        All[(code.UserId, code.Purpose)] = code;
        return Task.CompletedTask;
    }

    public Task IncrementFailedAttemptsAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default)
    {
        if (All.TryGetValue((userId, purpose), out var c)) c.FailedAttempts++;
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(Guid userId, EmailCodePurpose purpose, CancellationToken ct = default) =>
        Task.FromResult(All.Remove((userId, purpose)));
}

/// <summary>Gönderilen e-postaları saklar; istenirse gönderim hatası verir.</summary>
internal sealed class CapturingEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];
    public bool Fail { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (Fail) throw new InvalidOperationException("SMTP kapalı");
        Sent.Add(message);
        return Task.CompletedTask;
    }

    /// <summary>Son e-postanın konusundaki 6 haneli kod.</summary>
    public string LastCode => System.Text.RegularExpressions.Regex.Match(Sent[^1].Subject, @"\d{6}").Value;
}

/// <summary>Elle ilerletilen saat.</summary>
internal sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;
}
