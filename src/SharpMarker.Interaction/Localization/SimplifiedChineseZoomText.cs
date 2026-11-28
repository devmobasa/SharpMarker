namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseZoomText : ZoomText
{
    private readonly string _readout;

    private readonly string _lockedReadout;

    private readonly string _percentage;

    private readonly string _lockedPercentage;

    private static readonly Dictionary<PanDirection, string> MoveCaptions = new( )
    {
        [PanDirection.Left] = "向左滚动",
        [PanDirection.Up] = "向上滚动",
        [PanDirection.Down] = "向下滚动",
        [PanDirection.Right] = "向右滚动"
    };

    public SimplifiedChineseZoomText( Func<string, string>? transform = null ) : base( MoveCaptions, transform )
    {
        transform ??= static value => value;
        _readout = transform( "缩放 {0:0}%" );
        _lockedReadout = transform( "缩放 {0:0}%，已锁定" );
        _percentage = transform( "{0:0}%" );
        _lockedPercentage = transform( "{0:0}% · 已锁定" );
        Reset = transform( "重置" );
        Frozen = transform( "已冻结" );
        GoLive = transform( "恢复实时" );
        PanHelpLabel = transform( "缩放标签片箭头" );
        PanHelpAction = transform( "滚动视图；按住可连续滚动" );
    }

    public override string Readout( float zoom, bool locked ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, locked ? _lockedReadout : _readout, MathF.Round( zoom * LocalNames.PercentPerUnit ) );

    public override string Percentage( float zoom, bool locked ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture,
            locked ? _lockedPercentage : _percentage, MathF.Round( zoom * LocalNames.PercentPerUnit ) );

    public override string Reset { get; }

    public override string Frozen { get; }

    public override string GoLive { get; }

    public override string PanHelpLabel { get; }

    public override string PanHelpAction { get; }
}

file static class LocalNames
{
    internal const int PercentPerUnit = 100;
}
