namespace SharpMarker.Config;

public sealed partial record DrawingConfig
{
    public int ReplayHoldFirstSeconds { get; init; } = ReplayLimits.DefaultHoldFirstSeconds;

    public int ReplayHoldLastSeconds { get; init; } = ReplayLimits.DefaultHoldLastSeconds;

    public ReplaySize ReplaySize { get; init; } = ReplaySize.Automatic;

    public ReplayLivePage ReplayLivePage { get; init; } = ReplayLivePage.White;

    public ReplayPacing ReplayPacing { get; init; } = ReplayPacing.EvenSteps;

    public ReplayPageTransition ReplayPageTransition { get; init; } = ReplayPageTransition.HardCut;

    public bool ReplayAnimateStrokes { get; init; } = true;

    public int ReplayLastSteps { get; init; } = ReplayLimits.DefaultLastSteps;

    public int ReplayLastMinutes { get; init; } = ReplayLimits.DefaultLastMinutes;

    private DrawingConfig WithNormalizedReplay( ) => this with
    {
        ReplayHoldFirstSeconds = Math.Clamp( ReplayHoldFirstSeconds, 0, ReplayLimits.MaximumHoldFirstSeconds ),
        ReplayHoldLastSeconds = Math.Clamp( ReplayHoldLastSeconds, 0, ReplayLimits.MaximumHoldLastSeconds ),
        ReplaySize = Enum.IsDefined( ReplaySize ) ? ReplaySize : ReplaySize.Automatic,
        ReplayLivePage = Enum.IsDefined( ReplayLivePage ) ? ReplayLivePage : ReplayLivePage.White,
        ReplayPacing = Enum.IsDefined( ReplayPacing ) ? ReplayPacing : ReplayPacing.EvenSteps,
        ReplayPageTransition = Enum.IsDefined( ReplayPageTransition ) ? ReplayPageTransition : ReplayPageTransition.HardCut,
        ReplayLastSteps = Math.Clamp( ReplayLastSteps, 1, ReplayLimits.MaximumLastSteps ),
        ReplayLastMinutes = Math.Clamp( ReplayLastMinutes, 1, ReplayLimits.MaximumLastMinutes )
    };
}

/// <summary>The ranges of the replay settings, shared with Settings' fields.</summary>
public static class ReplayLimits
{
    public const int DefaultHoldFirstSeconds = 0;

    public const int MaximumHoldFirstSeconds = 5;

    public const int DefaultHoldLastSeconds = 2;

    public const int MaximumHoldLastSeconds = 10;

    public const int DefaultLastSteps = 10;

    public const int MaximumLastSteps = 1000;

    public const int DefaultLastMinutes = 10;

    /// <summary>A day of drawing.</summary>
    public const int MaximumLastMinutes = 1440;
}
