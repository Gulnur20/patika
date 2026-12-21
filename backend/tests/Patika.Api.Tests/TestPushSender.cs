using System.Collections.Concurrent;
using Patika.Application.Abstractions;

namespace Patika.Api.Tests;

/// <summary>Push bildirimlerini Expo'ya göndermek yerine saklar.</summary>
public sealed class TestPushSender : IPushSender
{
    private readonly ConcurrentQueue<PushMessage> _sent = new();

    /// <summary>Bu adreslere gönderince "uygulama silinmiş" (DeviceNotRegistered) denir.</summary>
    public ConcurrentDictionary<string, bool> Unregistered { get; } = new();

    public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct = default)
    {
        foreach (var m in messages) _sent.Enqueue(m);
        IReadOnlyList<string> invalid = messages.Where(m => Unregistered.ContainsKey(m.Token)).Select(m => m.Token).ToList();
        return Task.FromResult(invalid);
    }

    /// <summary>Gönderim arka planda: bu adrese bir şey gelene kadar (en fazla 5 sn) bekler.</summary>
    public async Task<List<PushMessage>> WaitForAsync(string token, int count = 1)
    {
        for (var i = 0; i < 100; i++)
        {
            var found = _sent.Where(m => m.Token == token).ToList();
            if (found.Count >= count) return found;
            await Task.Delay(50);
        }
        return _sent.Where(m => m.Token == token).ToList();
    }

    public IReadOnlyList<PushMessage> To(string token) => _sent.Where(m => m.Token == token).ToList();
}
