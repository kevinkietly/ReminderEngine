using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Validation;

namespace ReminderEngine.Api.Tests.Validation;

public class ItemValidatorTests
{
    private static readonly Dictionary<string, DateOnly> DueDate = new() { ["DueDate"] = new DateOnly(2026, 3, 5) };

    private static ItemRequest Valid(OwnerRequest? owner = null, Dictionary<string, DateOnly>? dates = null) =>
        new("Renew test certificate", owner ?? new OwnerRequest("Test Owner", "owner@example.com", "+15555550100"), dates ?? DueDate);

    [Fact]
    public void Validate_ValidItem_HasNoErrors()
    {
        Assert.Empty(ItemValidator.Validate(Valid()));
    }

    [Fact]
    public void Validate_OwnerWithNameOnly_HasNoErrors()
    {
        Assert.Empty(ItemValidator.Validate(Valid(owner: new OwnerRequest("Test Owner"))));
    }

    [Fact]
    public void Validate_MissingTitleAndOwner_AreRejected()
    {
        var errors = ItemValidator.Validate(new ItemRequest(null, null));
        Assert.Equal(["owner", "title"], errors.Keys.Order());
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("owner@example")]
    [InlineData("a b@example.com")]
    public void Validate_BadEmail_IsRejected(string email)
    {
        Assert.Contains("owner.email", ItemValidator.Validate(Valid(owner: new OwnerRequest("Test Owner", email))).Keys);
    }

    [Theory]
    [InlineData("5555550100")]
    [InlineData("+0555550100")]
    [InlineData("+1 555 555 0100")]
    public void Validate_PhoneNotE164_IsRejected(string phone)
    {
        Assert.Contains("owner.phone", ItemValidator.Validate(Valid(owner: new OwnerRequest("Test Owner", Phone: phone))).Keys);
    }

    [Fact]
    public void Validate_DateFieldsDifferingOnlyByCase_AreRejected()
    {
        var dates = new Dictionary<string, DateOnly>
        {
            ["DueDate"] = new DateOnly(2026, 3, 5),
            ["dueDate"] = new DateOnly(2026, 3, 6),
        };

        Assert.Contains("dates.dueDate", ItemValidator.Validate(Valid(dates: dates)).Keys);
    }

    [Fact]
    public void Validate_BadDateFieldName_IsRejected()
    {
        var dates = new Dictionary<string, DateOnly> { ["due date"] = new DateOnly(2026, 3, 5) };
        Assert.Contains("dates.due date", ItemValidator.Validate(Valid(dates: dates)).Keys);
    }
}
