namespace SharpMarker.Config;

/// <summary>The presenter timer's authored defaults. The time left itself is never stored.</summary>
public sealed partial record PresentationConfig
{
    public int TimerMinutes { get; init; } = PresenterTimerLimits.DefaultMinutes;

    public BadgePosition TimerPosition { get; init; } = BadgePosition.TopRight;

    /// <summary>Entering Presenter mode shows the timer and starts it from full, and leaving pauses it.</summary>
    public bool TimerStartsWithPresenter { get; init; }

    private PresentationConfig WithNormalizedTimer( ) => this with
    {
        TimerMinutes = Math.Clamp( TimerMinutes, PresenterTimerLimits.MinimumMinutes, PresenterTimerLimits.MaximumMinutes ),
        TimerPosition = Enum.IsDefined( TimerPosition ) ? TimerPosition : BadgePosition.TopRight
    };
}

public static class PresenterTimerLimits
{
    public const int DefaultMinutes = 15;

    public const int MinimumMinutes = 1;

    public const int MaximumMinutes = 600;
}
