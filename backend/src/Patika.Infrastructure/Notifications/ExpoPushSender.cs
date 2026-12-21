using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Patika.Application.Abstractions;

namespace Patika.Infrastructure.Notifications;

public sealed class PushOptions
{
    public const string SectionName = "Push";

    public string BaseUrl { get; set; } = "https://exp.host/--/api/v2/push/send";

    /// <summary>Expo panelinde "enhanced push security" açıldıysa gerekir; yoksa boş kalır.</summary>
    public string? AccessToken { get; set; }
}

/// <summary>
/// Expo'nun push servisi (https://exp.host): telefona bildirimi Google'a (FCM) o iletir.
/// İstek başına en fazla 100 bildirim. Cevaptaki her bilet sırayla bir bildirime karşılık gelir;
/// "DeviceNotRegistered" diyen adreslere bir daha gönderilmemeli (uygulama silinmiş).
/// </summary>
public sealed class ExpoPushSender(HttpClient http, IOptions<PushOptions> options) : IPushSender
{
    public const int BatchSize = 100;

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct = default)
    {
        var invalid = new List<string>();
        foreach (var batch in messages.Chunk(BatchSize))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.BaseUrl)
            {
                Content = JsonContent.Create(batch.Select(m => new ExpoMessage(
                    m.Token, m.Title, m.Body, new ExpoData(m.TrailId.ToString()), "default", "default")).ToArray())
            };
            if (!string.IsNullOrEmpty(options.Value.AccessToken))
                request.Headers.Authorization = new("Bearer", options.Value.AccessToken);

            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<ExpoResponse>(ct);
            var tickets = result?.Data ?? [];
            for (var i = 0; i < Math.Min(tickets.Length, batch.Length); i++)
                if (tickets[i].Details?.Error == "DeviceNotRegistered")
                    invalid.Add(batch[i].Token);
        }
        return invalid;
    }

    private sealed record ExpoMessage(
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("body")] string Body,
        [property: JsonPropertyName("data")] ExpoData Data,
        [property: JsonPropertyName("sound")] string Sound,
        [property: JsonPropertyName("channelId")] string ChannelId);

    private sealed record ExpoData([property: JsonPropertyName("trailId")] string TrailId);

    private sealed record ExpoResponse([property: JsonPropertyName("data")] ExpoTicket[]? Data);

    private sealed record ExpoTicket(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("details")] ExpoDetails? Details);

    private sealed record ExpoDetails([property: JsonPropertyName("error")] string? Error);
}
