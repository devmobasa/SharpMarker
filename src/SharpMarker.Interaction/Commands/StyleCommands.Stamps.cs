using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    internal Outcome ChooseStampGlyph( StampGlyph glyph )
    {
        if ( !Enum.IsDefined( glyph ) )
        {
            return Outcome.Consumed;
        }

        var value = new PropertyValue.Choice( StampChoices.Value( glyph ) );
        SetDefaultProperty( DomainTokens.DrawingPropertyNames.StampGlyph, value );
        var edit = BeginStyleEdit( );
        edit?.Preview( DomainTokens.DrawingPropertyNames.StampGlyph, value );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }

    private Outcome CycleStampGlyph( )
    {
        var current = StampChoices.GlyphOf( State.PrimaryShape ) ?? State.Session.Tools.StampGlyph;
        var glyphs = Enum.GetValues<StampGlyph>( );

        return ChooseStampGlyph( glyphs[(( int ) current + 1) % glyphs.Length] );
    }

    private bool SetStampDefault( string id, PropertyValue value )
    {
        var tools = State.Session.Tools;
        if ( id == DomainTokens.DrawingPropertyNames.StampGlyph && value is PropertyValue.Choice choice && StampChoices.Parse( choice.Value ) is { } glyph )
        {
            _owner.Publisher.Publish( State.Session with { Tools = tools with { StampGlyph = glyph } } );

            return true;
        }

        if ( id == DomainTokens.DrawingPropertyNames.StampSize && value is PropertyValue.Number number && float.IsFinite( number.Value ) )
        {
            var size = Math.Clamp( number.Value, StampLimits.MinimumSize, StampLimits.MaximumSize );
            _owner.Publisher.Publish( State.Session with { Tools = tools with { StampSize = size } } );

            return true;
        }

        return false;
    }
}
