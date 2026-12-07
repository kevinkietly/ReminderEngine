namespace ReminderEngine.Core.Evaluation;

/// <summary>Settings for <see cref="RuleEvaluator"/>.</summary>
public sealed record EvaluatorOptions
{
    /// <summary>Default catch-up window (spec section 9.2).</summary>
    public static readonly TimeSpan DefaultCatchUpWindow = TimeSpan.FromHours(24);

    private readonly TimeSpan _catchUpWindow = DefaultCatchUpWindow;

    /// <summary>
    /// How far back an occurrence may have become due and still be returned. Covers worker
    /// downtime; anything older is treated as missed rather than sent late. Must be positive.
    /// </summary>
    public TimeSpan CatchUpWindow
    {
        get => _catchUpWindow;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            _catchUpWindow = value;
        }
    }
}
