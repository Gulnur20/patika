using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Patika.Application.Abstractions;
using Patika.Infrastructure.Notifications;

namespace Patika.Infrastructure.Tests;

public class ExpoPushSenderTests
{
    private sealed class FakeExpo(Func<int, string> respond) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];
        public List<string?> Auth { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            Bodies.Add(body);
            Auth.Add(request.Headers.Authorization?.ToString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respond(Bodies.Count), Encoding.UTF8, "application/json")
            };
        }
    }

    private static PushMessage Message(int i) => new($"ExponentPushToken[{i}]", "Başlık", "Metin", Guid.Empty);

    [Fact]
    public async Task SendsJson_AndReturnsUnregisteredTokens()
    {
        var expo = new FakeExpo(_ => """
            {"data":[{"status":"ok","id":"a"},
                     {"status":"error","message":"not registered","details":{"error":"DeviceNotRegistered"}},
                     {"status":"error","message":"too big","details":{"error":"MessageTooBig"}}]}
            """);
        var sender = new ExpoPushSender(new HttpClient(expo), Options.Create(new PushOptions { AccessToken = "gizli" }));

        var invalid = await sender.SendAsync([Message(1), Message(2), Message(3)]);

        Assert.Equal(["ExponentPushToken[2]"], invalid);
        Assert.Contains("\"to\":\"ExponentPushToken[1]\"", expo.Bodies[0]);
        Assert.Contains("\"channelId\":\"default\"", expo.Bodies[0]);
        Assert.Contains("\"trailId\":", expo.Bodies[0]);
        Assert.Equal("Bearer gizli", expo.Auth[0]);
    }

    [Fact]
    public async Task SplitsIntoBatchesOf100()
    {
        var expo = new FakeExpo(_ => """{"data":[]}""");
        var sender = new ExpoPushSender(new HttpClient(expo), Options.Create(new PushOptions()));

        await sender.SendAsync(Enumerable.Range(0, 250).Select(Message).ToList());

        Assert.Equal(3, expo.Bodies.Count);
        Assert.Null(expo.Auth[0]); // anahtar yoksa başlık da yok
    }
}
