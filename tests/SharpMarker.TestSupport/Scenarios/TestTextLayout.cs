using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>Independent fixed cell metrics for interaction tests; no raster or system-font dependency.</summary>
internal sealed class TestTextLayout : ITextLayoutEngine
{
    public ImmutableArray<int> DistinctTextWeights( TextStyle style, out int current )
    {
        current = style.Weight;

        return [300, 400, 500, 600, 700, 900];
    }

    public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null )
    {
        var lines = text.Split( '\n' );
        var offset = 0;
        var result = ImmutableArray.CreateBuilder<TextLine>( );
        for ( var index = 0; index < lines.Length; index++ )
        {
            var line = lines[index];
            var carets = Enumerable
                .Range( 0, line.Length + 1 )
                .Select( cell => new CaretStop( offset + cell, cell * style.Size / 2 ) );

            result.Add( new( line, offset, (index + 1) * style.Size, [.. carets], index * style.Size, style.Size ) );
            offset += line.Length + 1;
        }

        return new( new( lines.Max( line => line.Length ) * style.Size / 2, lines.Length * style.Size ), result.ToImmutable( ) );
    }
}
