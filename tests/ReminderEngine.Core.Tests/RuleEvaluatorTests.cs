using ReminderEngine.Core.Evaluation;
using ReminderEngine.Core.Model;
using static ReminderEngine.Core.Tests.TestData;

namespace ReminderEngine.Core.Tests;

public class RuleEvaluatorTests
{
    private readonly RuleEvaluator _evaluator = new();

    // Item due 2027-05-13; "3 days before" fires 2027-05-10 at 09:00 PDT = 16:00 UTC.
    private static readonly DateOnly Due = new(2027, 5, 13);
    private static readonly DateOnly FireDate = new(2027, 5, 10);
    private static readonly DateTimeOffset FireAt = Utc(2027, 5, 10, 16);
    private static readonly Rule ThreeDaysBefore = Rule(new DaysBeforeDate(DueDate, 3));

    private IReadOnlyList<Occurrence> Evaluate(Rule rule, Item item, DateTimeOffset now, IReadOnlySet<OccurrenceKey>? fired = null) =>
        _evaluator.Evaluate([rule], [item], now, fired);

    // ---- When it fires ----

    [Fact]
    public void Fires_AtSendTimeOnFireDate()
    {
        var occurrence = Assert.Single(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt));

        Assert.Equal(new OccurrenceKey(RuleId, ItemId, FireDate), occurrence.Key);
        Assert.Equal(FireAt, occurrence.DueAtUtc);
        Assert.Equal(Channel.Email, occurrence.Channel);
        Assert.Equal("owner@example.test", occurrence.Recipient);
    }

    [Fact]
    public void DoesNotFire_OneMinuteBeforeSendTime()
    {
        Assert.Empty(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt.AddMinutes(-1)));
    }

    [Fact]
    public void FireDate_IsTheRulesLocalDate_NotTheUtcDate()
    {
        // 2027-05-10 01:00 UTC is still 2027-05-09 18:00 in Vancouver.
        Assert.Empty(Evaluate(ThreeDaysBefore, ItemDue(Due), Utc(2027, 5, 10, 1)));
    }

    [Fact]
    public void NowWithAnyOffset_IsTreatedAsTheSameInstant()
    {
        var nowInTokyo = FireAt.ToOffset(TimeSpan.FromHours(9));

        Assert.Single(Evaluate(ThreeDaysBefore, ItemDue(Due), nowInTokyo));
    }

    // DST tests use Los Angeles, whose 2027 transitions (March 14 and November 7) are the same in
    // every tzdata release. Vancouver's are not: tzdata 2026 puts it on permanent UTC-7 from November 2026.
    private const string LosAngeles = "America/Los_Angeles";

    [Fact]
    public void Fires_AtLocalSendTime_OnSpringForwardDay()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 1), timeZoneId: LosAngeles);
        var item = ItemDue(new DateOnly(2027, 3, 15)); // fires 2027-03-14, the day clocks go forward

        Assert.Empty(Evaluate(rule, item, Utc(2027, 3, 14, 15, 59)));
        Assert.Equal(Utc(2027, 3, 14, 16), Assert.Single(Evaluate(rule, item, Utc(2027, 3, 14, 16))).DueAtUtc);
    }

    [Fact]
    public void Fires_OnceOnly_WhenSendTimeIsRepeatedOnFallBackDay()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 0), timeZoneId: LosAngeles, sendAt: new TimeOnly(1, 30));
        var item = ItemDue(new DateOnly(2027, 11, 7));
        var first = Assert.Single(Evaluate(rule, item, Utc(2027, 11, 7, 8, 30)));

        // An hour later the wall clock reads 01:30 again; the occurrence is already recorded.
        Assert.Empty(Evaluate(rule, item, Utc(2027, 11, 7, 9, 30), new HashSet<OccurrenceKey> { first.Key }));
    }

    [Fact]
    public void OverdueRule_FiresOnLeapDay()
    {
        var rule = Rule(new DaysAfterDate(DueDate, 1));
        var item = ItemDue(new DateOnly(2028, 2, 28));

        var occurrence = Assert.Single(Evaluate(rule, item, Utc(2028, 2, 29, 18)));
        Assert.Equal(new DateOnly(2028, 2, 29), occurrence.Key.FireDate);
    }

    [Fact]
    public void FixedDateRule_FiresForEveryItem()
    {
        var rule = Rule(new OnFixedDate(new DateOnly(2027, 6, 1)));
        Item[] items = [ItemDue(Due, id: Guid.NewGuid()), ItemWithoutDates(id: Guid.NewGuid())];

        Assert.Equal(2, _evaluator.Evaluate([rule], items, Utc(2027, 6, 1, 16)).Count);
    }

    // ---- When it does not fire ----

    [Fact]
    public void DisabledRule_NeverFires()
    {
        var rule = ThreeDaysBefore with { IsEnabled = false };

        Assert.Empty(Evaluate(rule, ItemDue(Due), FireAt));
    }

    [Fact]
    public void ItemWithoutTheDateField_NeverFires()
    {
        Assert.Empty(Evaluate(ThreeDaysBefore, ItemWithoutDates(), FireAt));
    }

    [Fact]
    public void SmsRule_Skips_OwnerWithoutPhone()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 3), Channel.Sms);
        var owner = new Contact("Email only", Email: "emailonly@example.test");

        Assert.Empty(Evaluate(rule, ItemDue(Due, owner: owner), FireAt));
    }

    [Fact]
    public void Detailed_ReportsOwnerWithoutAddress_AsNoAddress()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 3), Channel.Sms);
        var owner = new Contact("Email only", Email: "emailonly@example.test");

        var result = _evaluator.EvaluateDetailed([rule], [ItemDue(Due, owner: owner)], FireAt);

        Assert.Empty(result.Due);
        var skipped = Assert.Single(result.NoAddress);
        Assert.Equal(new OccurrenceKey(RuleId, ItemId, FireDate), skipped.Key);
        Assert.Equal(Channel.Sms, skipped.Channel);
    }

    [Fact]
    public void Detailed_DoesNotReportNoAddress_ForAlreadyFiredKey()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 3), Channel.Sms);
        var owner = new Contact("Email only", Email: "emailonly@example.test");
        var fired = new HashSet<OccurrenceKey> { new(RuleId, ItemId, FireDate) };

        var result = _evaluator.EvaluateDetailed([rule], [ItemDue(Due, owner: owner)], FireAt, fired);

        Assert.Empty(result.NoAddress);
    }

    [Fact]
    public void SmsRule_SendsToPhone()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 3), Channel.Sms);

        Assert.Equal("+15555550100", Assert.Single(Evaluate(rule, ItemDue(Due), FireAt)).Recipient);
    }

    // ---- Catch-up after downtime ----

    [Fact]
    public void CatchesUp_WithinWindow()
    {
        Assert.Single(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt.AddHours(23).AddMinutes(59)));
    }

    [Fact]
    public void Skips_OccurrenceExactlyAtWindowEdge()
    {
        Assert.Empty(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt.AddHours(24)));
    }

    [Fact]
    public void Skips_OccurrenceOlderThanWindow()
    {
        Assert.Empty(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt.AddDays(3)));
    }

    [Fact]
    public void CatchUpWindow_IsConfigurable()
    {
        var evaluator = new RuleEvaluator(new EvaluatorOptions { CatchUpWindow = TimeSpan.FromHours(1) });

        Assert.Single(evaluator.Evaluate([ThreeDaysBefore], [ItemDue(Due)], FireAt.AddMinutes(59)));
        Assert.Empty(evaluator.Evaluate([ThreeDaysBefore], [ItemDue(Due)], FireAt.AddMinutes(61)));
    }

    [Fact]
    public void CatchUpWindow_MustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new EvaluatorOptions { CatchUpWindow = TimeSpan.Zero });
    }

    // ---- Duplicate firing ----

    [Fact]
    public void SameInputs_GiveSameKey_OnEveryRunInsideTheWindow()
    {
        var first = Assert.Single(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt));
        var later = Assert.Single(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt.AddHours(5)));

        Assert.Equal(first, later);
    }

    [Fact]
    public void AlreadyFiredKey_IsNotReturnedAgain()
    {
        var fired = new HashSet<OccurrenceKey> { new(RuleId, ItemId, FireDate) };

        Assert.Empty(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt.AddMinutes(1), fired));
    }

    [Fact]
    public void RunningEveryMinuteForTwoDays_FiresExactlyOnce()
    {
        var fired = new HashSet<OccurrenceKey>();
        var sends = 0;

        for (var now = FireAt.AddDays(-1); now <= FireAt.AddDays(1); now = now.AddMinutes(1))
        {
            foreach (var occurrence in Evaluate(ThreeDaysBefore, ItemDue(Due), now, fired))
            {
                fired.Add(occurrence.Key);
                sends++;
            }
        }

        Assert.Equal(1, sends);
    }

    [Fact]
    public void DuplicateRulesAndItemsInInput_ProduceOneOccurrence()
    {
        var item = ItemDue(Due);

        Assert.Single(_evaluator.Evaluate([ThreeDaysBefore, ThreeDaysBefore], [item, item], FireAt));
    }

    [Fact]
    public void RescheduledItem_GetsANewOccurrence()
    {
        var firstKey = Assert.Single(Evaluate(ThreeDaysBefore, ItemDue(Due), FireAt)).Key;
        var moved = ItemDue(Due.AddDays(1)); // due date pushed back a day after the first reminder

        var second = Assert.Single(Evaluate(ThreeDaysBefore, moved, FireAt.AddDays(1), new HashSet<OccurrenceKey> { firstKey }));
        Assert.Equal(FireDate.AddDays(1), second.Key.FireDate);
    }

    // ---- Shape of the result ----

    [Fact]
    public void Results_AreOrderedByDueTimeThenRuleThenItem()
    {
        var ruleB = Rule(new DaysBeforeDate(DueDate, 3), id: Guid.Parse("00000000-0000-0000-0000-00000000a002"));
        var early = Rule(new DaysBeforeDate(DueDate, 3), sendAt: new TimeOnly(8, 0), id: Guid.Parse("00000000-0000-0000-0000-00000000a003"));
        var item2 = ItemDue(Due, id: Guid.Parse("00000000-0000-0000-0000-00000000b002"));

        var result = _evaluator.Evaluate([ruleB, ThreeDaysBefore, early], [item2, ItemDue(Due)], FireAt);

        Assert.Equal(
            [(early.Id, ItemId), (early.Id, item2.Id), (RuleId, ItemId), (RuleId, item2.Id), (ruleB.Id, ItemId), (ruleB.Id, item2.Id)],
            result.Select(o => (o.Key.RuleId, o.Key.ItemId)));
    }

    [Fact]
    public void NoRulesOrNoItems_GiveNoOccurrences()
    {
        Assert.Empty(_evaluator.Evaluate([], [ItemDue(Due)], FireAt));
        Assert.Empty(_evaluator.Evaluate([ThreeDaysBefore], [], FireAt));
    }
}
