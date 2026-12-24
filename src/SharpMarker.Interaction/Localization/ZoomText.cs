using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public enum PanDirection
{
    Left, Up, Down, Right
}

/// <summary>The zoom pill's readout and actions.</summary>
public sealed class ZoomText
{
    private const int PercentPerUnit = 100;

    public required IReadOnlyDictionary<PanDirection, string> Moves { get; init; }

    public required string PanHelpLabel { get; init; }

    public required string PanHelpAction { get; init; }

    public required string ReadoutFormat { get; init; }

    public required string LockedReadoutFormat { get; init; }

    public required string PercentageFormat { get; init; }

    public required string LockedPercentageFormat { get; init; }

    public required string Reset { get; init; }

    public required string Frozen { get; init; }

    public required string GoLive { get; init; }

    public string Readout( float zoom, bool locked ) =>
        string.Format( CultureInfo.InvariantCulture, locked ? LockedReadoutFormat : ReadoutFormat, MathF.Round( zoom * PercentPerUnit ) );

    public string Percentage( float zoom, bool locked ) =>
        string.Format( CultureInfo.InvariantCulture, locked ? LockedPercentageFormat : PercentageFormat, MathF.Round( zoom * PercentPerUnit ) );

    public static ZoomText English { get; } = new( )
    {
        Moves = new Dictionary<PanDirection, string>
        {
            [PanDirection.Left] = "Scroll left",
            [PanDirection.Up] = "Scroll up",
            [PanDirection.Down] = "Scroll down",
            [PanDirection.Right] = "Scroll right"
        }.ToFrozenDictionary( ),
        ReadoutFormat = "Zoom {0:0}%",
        LockedReadoutFormat = "Zoom {0:0}% locked",
        PercentageFormat = "{0:0}%",
        LockedPercentageFormat = "{0:0}% · locked",
        Reset = "Reset",
        Frozen = "Frozen",
        GoLive = "Go live",
        PanHelpLabel = "Zoom pill arrows",
        PanHelpAction = "Scroll the view; hold to repeat"
    };

    public static ZoomText SimplifiedChinese { get; } = new( )
    {
        Moves = new Dictionary<PanDirection, string>
        {
            [PanDirection.Left] = "向左滚动",
            [PanDirection.Up] = "向上滚动",
            [PanDirection.Down] = "向下滚动",
            [PanDirection.Right] = "向右滚动"
        }.ToFrozenDictionary( ),
        ReadoutFormat = "缩放 {0:0}%",
        LockedReadoutFormat = "缩放 {0:0}%，已锁定",
        PercentageFormat = "{0:0}%",
        LockedPercentageFormat = "{0:0}% · 已锁定",
        Reset = "重置",
        Frozen = "已冻结",
        GoLive = "恢复实时",
        PanHelpLabel = "缩放标签片箭头",
        PanHelpAction = "滚动视图；按住可连续滚动"
    };
}
