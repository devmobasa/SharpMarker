using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChinesePresetsText : PresetsText
{
    public override string BalancedPalette => "均衡调色板…";

    public override string BalancedPaletteTitle => "均衡调色板";

    public override string BalancedPaletteHelp => "色相等距分布，感知亮度相同，各颜色看起来一样亮、一样重。它会向草稿添加一个调色板；放弃更改即可撤销。";

    public override string ColorCount => "颜色数";

    public override string ReadsOn => "适用于";

    public override string AddBalancedPalette => "添加调色板";

    public override string HardToSeeOnWhiteboard => "在白板上难以看清";

    public override string HardToSeeOnBlackboard => "在黑板上难以看清";

    public override string BoardTone( BoardTone tone ) => tone switch
    {
        Domain.BoardTone.Light => "浅色画板",
        Domain.BoardTone.Dark => "深色画板",
        _ => "浅色和深色画板"
    };

    public override string BalancedPaletteName( BoardTone tone ) => $"均衡 · {BoardTone( tone )}";

    public override string ChipWarning( string hex, string warning ) => $"{hex} · {warning}";
}
