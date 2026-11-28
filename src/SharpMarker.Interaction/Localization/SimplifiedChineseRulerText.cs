namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseRulerText : RulerText
{
    public SimplifiedChineseRulerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        CloseTheRulerFirst = transform( "先关闭标尺" );
        MeasureHint = transform( "拖动测量或点击窗口 · Esc 关闭" );
        MeasureAgainHint = transform( "拖动或点击窗口以重新测量 · Esc 关闭" );
    }

    public override string CloseTheRulerFirst { get; }

    public override string MeasureHint { get; }

    public override string MeasureAgainHint { get; }
}
