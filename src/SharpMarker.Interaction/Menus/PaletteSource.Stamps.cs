using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PaletteSource
{
    private static StampGlyph? StampGlyphOf( string property, PropertyValue value )
    {
        if ( property != DomainTokens.DrawingPropertyNames.StampGlyph || value is not PropertyValue.Choice choice )
        {
            return null;
        }

        return StampChoices.Parse( choice.Value );
    }

    private void AddStampResults( ImmutableArray<PaletteResult>.Builder rows )
    {
        var current = StampChoices.GlyphOf( state.PrimaryShape ) ?? Session.Tools.StampGlyph;
        foreach ( var glyph in Enum.GetValues<StampGlyph>( ) )
        {
            rows.Add( new( PaletteKind.Stamps, UiText.Domain.StampGlyphs[glyph], PaletteCommandNames.Stamp, glyph ) { Current = glyph == current } );
        }
    }
}
