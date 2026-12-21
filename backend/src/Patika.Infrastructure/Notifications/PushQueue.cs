using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Patika.Application.Abstractions;

namespace Patika.Infrastructure.Notifications;

/// <summary>
/// Bellekte bir kuyruk: istek bildirimi buraya bırakıp hemen döner, arka plandaki <see cref="PushDispatcher"/>
/// Expo'ya gönderir. Dolarsa (Expo çok yavaşsa) en eskiler atılır: bildirim kutusunda yine görünürler.
/// </summary>
public sealed class PushQueue : IPushQueue
{
    private readonly Channel<IReadOnlyList<PushMessage>> _channel =
        Channel.CreateBounded<IReadOnlyList<PushMessage>>(new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

    public ChannelReader<IReadOnlyList<PushMessage>> Reader => _channel.Reader;

    public void Enqueue(IReadOnlyList<PushMessage> messages)
    {
        if (messages.Count > 0) _channel.Writer.TryWrite(messages);
    }
}

/// <summary>Kuyruktaki bildirimleri gönderir; artık geçersiz olan telefon adreslerini veritabanından siler.</summary>
public sealed class PushDispatcher(PushQueue queue, IServiceScopeFactory scopes, ILogger<PushDispatcher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var messages in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<IPushSender>();
                var invalid = await sender.SendAsync(messages, stoppingToken);
                if (invalid.Count > 0)
                    await scope.ServiceProvider.GetRequiredService<INotificationRepository>()
                        .DeletePushTokensAsync(invalid, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // İnternet yoksa ya da Expo cevap vermezse: bildirim kutusunda zaten var, tekrar denemeye değmez.
                logger.LogWarning(e, "Push bildirimi gönderilemedi ({Count} adet)", messages.Count);
            }
        }
    }
}
