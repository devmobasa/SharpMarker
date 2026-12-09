namespace SharpMarker.Config;

public sealed record DaemonConfig
{
    public bool Enabled { get; init; } = true;

    public bool Tray { get; init; } = true;

    public bool AllowRemoteControl { get; init; } = true;

    public bool ShowQuestionMarkNumbers { get; init; } = true;

    public string? ToggleShortcut { get; init; }

    public string ActivationSignal { get; init; } = "SIGUSR1";

    public int ActivationDebounceMs { get; init; } = DaemonLimits.DefaultActivationDebounceMs;

    /// <summary>Off by default: an automatic check contacts the release feed, then the source repository if needed.</summary>
    public bool UpdateCheck { get; init; }

    /// <summary>On by default, as in Wayscriber: an automatic check also shows a desktop notification for a newer release once.</summary>
    public bool UpdateNotify { get; init; } = true;

    public int UpdateCheckHours { get; init; } = DaemonLimits.DefaultUpdateCheckHours;

    /// <summary>Empty selects the default GitHub releases endpoint. Invalid URLs fail closed at the feed boundary.</summary>
    public string UpdateFeedUrl { get; init; } = "";

    public bool UpdateIncludePreReleases { get; init; }

    public DaemonConfig Normalize( ) => this with
    {
        ToggleShortcut = global::SharpMarker.Config.ToggleShortcut.Normalize( ToggleShortcut ),
        ActivationSignal = ConfigValues
            .Text( ActivationSignal, "SIGUSR1" )
            .ToUpperInvariant( ),
        ActivationDebounceMs = Math.Clamp( ActivationDebounceMs, 0, DaemonLimits.MaximumActivationDebounceMs ),
        UpdateCheckHours = Math.Clamp( UpdateCheckHours, DaemonLimits.MinimumUpdateCheckHours, DaemonLimits.MaximumUpdateCheckHours ),
        UpdateFeedUrl = UpdateFeedUrl?.Trim( ) ?? ""
    };
}

