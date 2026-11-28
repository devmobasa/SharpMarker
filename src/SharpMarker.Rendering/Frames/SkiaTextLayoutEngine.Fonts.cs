using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

public sealed partial class SkiaTextLayoutEngine
{
    public ImmutableArray<int> DistinctTextWeights( TextStyle style, out int current )
    {
        _owner.Check( );
        if ( _fixture is not null )
        {
            // Fixture rendering synthesizes one bold face; production never synthesizes weights.
            current = style.Weight >= TextFormatting.Semibold ? TextFormatting.Bold : TextFormatting.Regular;

            return [TextFormatting.Regular, TextFormatting.Bold];
        }

        var currentFace = Face( style, null ).Face.Handle;
        var faces = new Dictionary<nint, (int Requested, int Distance)>( );
        foreach ( var weight in TextFormatting.Weights )
        {
            var face = Face( style with { Weight = weight }, null ).Face;

            var distance = Math.Abs( face.FontStyle.Weight - weight );
            if ( !faces.TryGetValue( face.Handle, out var previous ) || distance < previous.Distance )
            {
                faces[face.Handle] = (weight, distance);
            }
        }

        current = faces.TryGetValue( currentFace, out var resolved ) ? resolved.Requested : style.Weight;
        var requested = faces.Values.Select( face => face.Requested );

        return [.. requested.Order( )];
    }

    private SKTypeface? ResolveFace( TextStyle style, SKFontStyle fontStyle, int codepoint, string? language )
    {
        if ( codepoint == 0 )
        {
            return _fixture ?? SKTypeface.FromFamilyName( style.Family, fontStyle );
        }

        FallbackMatches++;
        if ( _fallbackFixture is not null )
        {
            // Fixture mode is closed: missing fixture glyphs never consult the machine's fonts.
            return _fallbackFixture;
        }

        var languages = language is null ? null : new[] { language };

        return SKFontManager.Default.MatchCharacter( style.Family, fontStyle, languages, codepoint ) ??
               SKTypeface.FromFamilyName( style.Family, fontStyle );
    }
}
