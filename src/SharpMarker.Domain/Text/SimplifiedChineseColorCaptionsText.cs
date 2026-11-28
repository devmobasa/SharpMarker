namespace SharpMarker.Domain;

public sealed class SimplifiedChineseColorCaptionsText : ColorCaptionsText
{
    public SimplifiedChineseColorCaptionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Red = transform( "红色" );
        White = transform( "白色" );
        Cream = transform( "奶油色" );
        Black = transform( "黑色" );
        Slate = transform( "石板灰" );
        ChalkGreen = transform( "黑板绿" );
        Blueprint = transform( "蓝图蓝" );
        Cork = transform( "软木色" );
        Yellow = transform( "黄色" );
        Orange = transform( "橙色" );
        Pink = transform( "粉色" );
        Purple = transform( "紫色" );
        Blue = transform( "蓝色" );
        Green = transform( "绿色" );
    }

    public override string Red { get; }

    public override string White { get; }

    public override string Cream { get; }

    public override string Black { get; }

    public override string Slate { get; }

    public override string ChalkGreen { get; }

    public override string Blueprint { get; }

    public override string Cork { get; }

    public override string Yellow { get; }

    public override string Orange { get; }

    public override string Pink { get; }

    public override string Purple { get; }

    public override string Blue { get; }

    public override string Green { get; }
}
