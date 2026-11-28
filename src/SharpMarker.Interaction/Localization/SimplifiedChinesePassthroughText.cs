namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePassthroughText : PassthroughText
{
    public SimplifiedChinesePassthroughText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Draw = transform( "绘制" );
        Pass = transform( "穿透" );
        Drawing = transform( "绘图" );
        PassThrough = transform( "穿透" );
        DrawingHeld = transform( "绘图 · 按住" );
        DrawingOneStroke = transform( "绘图 · 一笔" );
        ClicksReachTheDesktop = transform( "点击穿透到桌面" );
    }

    public override string Draw { get; }

    public override string Pass { get; }

    public override string Drawing { get; }

    public override string PassThrough { get; }

    public override string DrawingHeld { get; }

    public override string DrawingOneStroke { get; }

    public override string ClicksReachTheDesktop { get; }
}
