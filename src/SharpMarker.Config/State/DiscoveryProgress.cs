using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>Stable identities of the reference's discovery tips, with the toolbar reminder alongside them.</summary>
public enum DiscoveryTip
{
    Help, CommandPalette, QuickAccess, StatusBar, CanvasPopover, ZoomChip, ToolbarHidden, TouchGestures
}

public static class DiscoveryLimits
{
    public const int RepeatMaximum = 3;

    public const int SessionMaximum = 10000;

    public const int ToolbarReminderMaximum = 1;

    public const int TouchTipMaximum = 1;
}

public sealed record DiscoveryProgress
{
    public int Sessions { get; init; }

    public ImmutableDictionary<DiscoveryTip, int> Counts { get; init; } = ImmutableDictionary<DiscoveryTip, int>.Empty;

    public ImmutableArray<DiscoveryTip> Learned { get; init; } = [];

    public DiscoveryProgress Normalize( ) => this with
    {
        Sessions = Math.Clamp( Sessions, 0, DiscoveryLimits.SessionMaximum ),
        Counts = NormalizeCounts( ),
        Learned = NormalizeLearned( )
    };

    private ImmutableDictionary<DiscoveryTip, int> NormalizeCounts( ) => Counts
        .Where( pair => Enum.IsDefined( pair.Key ) )
        .ToImmutableDictionary( pair => pair.Key, pair => Math.Clamp( pair.Value, 0, DiscoveryLimits.RepeatMaximum ) );

    private ImmutableArray<DiscoveryTip> NormalizeLearned( ) => Learned.IsDefault ? [] :
        [.. Learned.Where( Enum.IsDefined ).Distinct( )];
}
