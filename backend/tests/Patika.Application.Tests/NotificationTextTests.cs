using Patika.Application.Abstractions;
using Patika.Application.Notifications;
using Patika.Domain.Entities;

namespace Patika.Application.Tests;

public class NotificationTextTests
{
    private static readonly NotificationNames Names = new("Karia Yolu", "ayse");

    [Fact]
    public void Review_TurkishAndEnglish()
    {
        Assert.Equal("ayse “Karia Yolu” rotana 4 yıldız verdi.",
            NotificationTexts.Push(NotificationType.Review, Names, 4, null, ownTrail: true, english: false).Body);
        Assert.Equal("ayse gave your trail “Karia Yolu” 4 stars.",
            NotificationTexts.Push(NotificationType.Review, Names, 4, null, ownTrail: true, english: true).Body);
    }

    [Fact]
    public void Condition_SaysFavoriteForNonOwners()
    {
        Assert.Equal("ayse favori rotan “Karia Yolu” için bildirdi: yol kapalı.",
            NotificationTexts.Push(NotificationType.Condition, Names, null, TrailConditionType.Closed, ownTrail: false, english: false).Body);
        Assert.Equal("ayse reported on your trail “Karia Yolu”: muddy.",
            NotificationTexts.Push(NotificationType.Condition, Names, null, TrailConditionType.Muddy, ownTrail: true, english: true).Body);
    }

    [Theory]
    [InlineData("ExponentPushToken[abcdefghij123]", true)]
    [InlineData("ExpoPushToken[abcdefghij12345]", true)]
    [InlineData("ExponentPushToken[abc", false)]
    [InlineData("rastgele-bir-metin-uzun-uzun", false)]
    [InlineData(null, false)]
    public void ExpoTokenFormat(string? token, bool valid) =>
        Assert.Equal(valid, NotificationInboxService.IsExpoToken(token));
}
