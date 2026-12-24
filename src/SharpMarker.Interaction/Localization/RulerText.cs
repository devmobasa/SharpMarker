namespace SharpMarker.Interaction.Localization;

/// <summary>The measuring tool's hints and refusal.</summary>
public sealed partial class RulerText
{
    public required string CloseTheRulerFirst { get; init; }

    public required string MeasureHint { get; init; }

    public required string MeasureAgainHint { get; init; }

    public static RulerText English { get; } = new( )
    {
        CloseTheRulerFirst = "Close the ruler first",
        MeasureHint = "Drag to measure or click a window · Esc closes",
        MeasureAgainHint = "Drag or click a window to measure again · Esc closes"
    };

    public static RulerText SimplifiedChinese { get; } = new( )
    {
        CloseTheRulerFirst = "先关闭标尺",
        MeasureHint = "拖动测量或点击窗口 · Esc 关闭",
        MeasureAgainHint = "拖动或点击窗口以重新测量 · Esc 关闭"
    };
}
