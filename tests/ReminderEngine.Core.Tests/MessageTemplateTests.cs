using ReminderEngine.Core.Model;
using static ReminderEngine.Core.Tests.TestData;

namespace ReminderEngine.Core.Tests;

public class MessageTemplateTests
{
    private static readonly DateOnly FireDate = new(2027, 5, 10);

    [Fact]
    public void FillsEveryPlaceholder()
    {
        var text = MessageTemplate.Render("Hi {owner}, {title} needs attention ({fireDate}).", ItemDue(new DateOnly(2027, 5, 13)), FireDate);

        Assert.Equal("Hi Test Owner, Renew test certificate needs attention (2027-05-10).", text);
    }

    [Fact]
    public void Placeholders_AreCaseInsensitive()
    {
        Assert.Equal("Renew test certificate", MessageTemplate.Render("{TITLE}", ItemDue(FireDate), FireDate));
    }

    [Fact]
    public void UnknownPlaceholder_IsLeftAsWritten()
    {
        Assert.Equal("{titel} is due", MessageTemplate.Render("{titel} is due", ItemDue(FireDate), FireDate));
    }

    [Fact]
    public void TemplateWithoutPlaceholders_IsUnchanged()
    {
        Assert.Equal("Plain text.", MessageTemplate.Render("Plain text.", ItemDue(FireDate), FireDate));
    }

    [Fact]
    public void ValuesContainingBraces_AreNotExpandedAgain()
    {
        var item = new Item(ItemId, "{owner}", Owner, new Dictionary<string, DateOnly>());

        Assert.Equal("{owner}", MessageTemplate.Render("{title}", item, FireDate));
    }
}
