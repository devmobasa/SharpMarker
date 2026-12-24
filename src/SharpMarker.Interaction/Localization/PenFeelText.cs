using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class PenFeelText
{
    public required string SmoothingLabel { get; init; }

    public required string DetectionLabel { get; init; }

    public required ImmutableArray<(string Name, string Hint)> Smoothing { get; init; }

    public required ImmutableArray<(string Name, string Hint)> Detection { get; init; }

    public required string SmoothingFormat { get; init; }

    public required string DetectionFormat { get; init; }

    public required string SteppedFormat { get; init; }

    public string Summary( int smoothing, int? detection )
    {
        var name = Smoothing[Math.Clamp( smoothing, 0, Smoothing.Length - 1 )].Name;
        if ( detection is not { } level )
        {
            return string.Format( CultureInfo.InvariantCulture, SmoothingFormat, name );
        }

        var detectionName = Detection[Math.Clamp( level, 0, Detection.Length - 1 )].Name;

        return string.Format( CultureInfo.InvariantCulture, DetectionFormat, name, detectionName );
    }

    /// <summary>A step of a Pen feel setting, named and counted, as in "Smoothing: Medium (3/6)".</summary>
    public string Stepped( string label, string level, int value, int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, SteppedFormat, label, level, value, maximum );

    public static PenFeelText English { get; } = new( )
    {
        SmoothingLabel = "Smoothing",
        DetectionLabel = "Shape detection",
        SmoothingFormat = "Smoothing: {0} (click to adjust)",
        DetectionFormat = "Smoothing: {0} · Shape detection: {1} (click to adjust)",
        SteppedFormat = "{0}: {1} ({2}/{3})",
        Smoothing =
        [
            ("Off", "Strokes stay exactly as drawn"),
            ("Minimal", "Irons out the finest jitter"),
            ("Light", "Evens out small wobbles"),
            ("Medium", "Steadies a shaky hand"),
            ("Strong", "Smooths out visible shake"),
            ("Stronger", "Rounds off small corners too"),
            ("Maximum", "Smoothest; tight corners soften")
        ],
        Detection =
        [
            ("Precise", "Only near-perfect strokes become shapes"),
            ("Careful", "Clean strokes become shapes"),
            ("Balanced", "Most deliberate strokes become shapes"),
            ("Forgiving", "Rough strokes become shapes"),
            ("Very forgiving", "Even quick scribbles become shapes")
        ]
    };

    public static PenFeelText SimplifiedChinese { get; } = new( )
    {
        SmoothingLabel = "平滑",
        DetectionLabel = "形状识别",
        SmoothingFormat = "平滑：{0}（点击调整）",
        DetectionFormat = "平滑：{0} · 形状识别：{1}（点击调整）",
        SteppedFormat = "{0}：{1}（{2}/{3}）",
        Smoothing =
        [
            ("关", "笔画保持原样"),
            ("最弱", "消除细微抖动"),
            ("轻度", "消除小幅晃动"),
            ("中", "稳定手部抖动"),
            ("强", "平滑明显抖动"),
            ("更强", "同时平滑小转角"),
            ("最强", "最平滑；尖角会变柔和")
        ],
        Detection =
        [
            ("精确", "仅将近乎完美的笔画识别为形状"),
            ("谨慎", "将清晰的笔画识别为形状"),
            ("均衡", "将多数有意绘制的笔画识别为形状"),
            ("宽松", "将粗略笔画识别为形状"),
            ("非常宽松", "连快速涂画也可识别为形状")
        ]
    };
}
