namespace SharpMarker.Domain;

public sealed class EnglishColorCaptionsText : ColorCaptionsText
{
    public EnglishColorCaptionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Red = transform( "Red" );
        White = transform( "White" );
        Cream = transform( "Cream" );
        Black = transform( "Black" );
        Slate = transform( "Slate" );
        ChalkGreen = transform( "Chalk green" );
        Blueprint = transform( "Blueprint" );
        Cork = transform( "Cork" );
        Yellow = transform( "Yellow" );
        Orange = transform( "Orange" );
        Pink = transform( "Pink" );
        Purple = transform( "Purple" );
        Blue = transform( "Blue" );
        Green = transform( "Green" );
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
