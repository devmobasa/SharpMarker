namespace SharpMarker.Interaction.Localization;

/// <summary>The passthrough chip and its states.</summary>
public sealed partial class PassthroughText
{
    public required string Draw { get; init; }

    public required string Pass { get; init; }

    public required string Drawing { get; init; }

    public required string PassThrough { get; init; }

    public required string DrawingHeld { get; init; }

    public required string DrawingOneStroke { get; init; }

    public required string ClicksReachTheDesktop { get; init; }

    public static PassthroughText English { get; } = new( )
    {
        Draw = "Draw",
        Pass = "Pass",
        Drawing = "Drawing",
        PassThrough = "Pass through",
        DrawingHeld = "Drawing · held",
        DrawingOneStroke = "Drawing · one stroke",
        ClicksReachTheDesktop = "Clicks reach the desktop"
    };

    public static PassthroughText SimplifiedChinese { get; } = new( )
    {
        Draw = "绘制",
        Pass = "穿透",
        Drawing = "绘图",
        PassThrough = "穿透",
        DrawingHeld = "绘图 · 按住",
        DrawingOneStroke = "绘图 · 一笔",
        ClicksReachTheDesktop = "点击穿透到桌面"
    };
}
