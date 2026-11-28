namespace SharpMarker.Interaction.Localization;

public sealed class EnglishRulerText : RulerText
{
    public EnglishRulerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        CloseTheRulerFirst = transform( "Close the ruler first" );
        MeasureHint = transform( "Drag to measure or click a window · Esc closes" );
        MeasureAgainHint = transform( "Drag or click a window to measure again · Esc closes" );
    }

    public override string CloseTheRulerFirst { get; }

    public override string MeasureHint { get; }

    public override string MeasureAgainHint { get; }
}
