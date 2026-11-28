namespace SharpMarker.Interaction.Localization;

public sealed class EnglishPassthroughText : PassthroughText
{
    public EnglishPassthroughText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Draw = transform( "Draw" );
        Pass = transform( "Pass" );
        Drawing = transform( "Drawing" );
        PassThrough = transform( "Pass through" );
        DrawingHeld = transform( "Drawing · held" );
        DrawingOneStroke = transform( "Drawing · one stroke" );
        ClicksReachTheDesktop = transform( "Clicks reach the desktop" );
    }

    public override string Draw { get; }

    public override string Pass { get; }

    public override string Drawing { get; }

    public override string PassThrough { get; }

    public override string DrawingHeld { get; }

    public override string DrawingOneStroke { get; }

    public override string ClicksReachTheDesktop { get; }
}
