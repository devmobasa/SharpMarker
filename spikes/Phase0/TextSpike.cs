using System.Globalization;
using Avalonia.Media.TextFormatting.Unicode;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace SharpMarker.Spikes;

internal sealed record TextResult( int Characters, double LayoutP95Ms, int Lines, int Glyphs, string FallbackFamily, bool GraphemeChecks, bool Passed );

internal sealed class TextSpike : IDisposable
{
    private sealed record Face( SKTypeface Typeface, SKFont Font, SKShaper Shaper ) : IDisposable
    {
        public void Dispose( )
        {
            Shaper.Dispose( );
            Font.Dispose( );
            Typeface.Dispose( );
        }
    }

    private readonly Face _primary;

    private readonly Dictionary<int, Face> _fallback = [];

    private readonly Dictionary<string, Face> _faces = [];

    public TextSpike( string font )
    {
        var face = SKTypeface.FromFile( font ) ?? throw new IOException( "Missing fixture font." );
        _primary = new( face, new SKFont( face, 16 ), new SKShaper( face ) );
    }

    private Face For( int codepoint )
    {
        if ( _primary.Font.GetGlyph( codepoint ) != 0 )
        {
            return _primary;
        }

        if ( _fallback.TryGetValue( codepoint, out var cached ) )
        {
            return cached;
        }

        var face = SKFontManager.Default.MatchCharacter( codepoint ) ?? throw new InvalidOperationException( $"No fallback for U+{codepoint:X}." );
        var key = $"{face.FamilyName}/{face.FontStyle.Weight}/{face.FontStyle.Width}/{face.FontStyle.Slant}";
        if ( !_faces.TryGetValue( key, out var resolved ) )
        {
            _faces[key] = resolved = new( face, new SKFont( face, 16 ), new SKShaper( face ) );
        }
        else if ( !ReferenceEquals( face, resolved.Typeface ) )
        {
            face.Dispose( );
        }

        return _fallback[codepoint] = resolved;
    }

    private (int Lines, int Glyphs) Layout( string text )
    {
        var stops = StringInfo.ParseCombiningCharacters( text );
        var prefix = new float[text.Length + 1];
        var glyphs = 0;
        var grapheme = 0;
        while ( grapheme < stops.Length )
        {
            var runStart = stops[grapheme];
            var face = For( char.ConvertToUtf32( text, runStart ) );
            var nextGrapheme = grapheme + 1;
            while ( nextGrapheme < stops.Length && ReferenceEquals( face, For( char.ConvertToUtf32( text, stops[nextGrapheme] ) ) ) )
            {
                nextGrapheme++;
            }

            var end = nextGrapheme < stops.Length ? stops[nextGrapheme] : text.Length;
            using var buffer = new HarfBuzzSharp.Buffer( );
            buffer.AddUtf16( text.AsSpan( runStart, end - runStart ) );
            buffer.GuessSegmentProperties( );
            buffer.Direction = Direction.LeftToRight;
            var shaped = face.Shaper.Shape( buffer, face.Font );
            glyphs += shaped.Codepoints.Length;
            var advances = new Dictionary<uint, float>( );
            for ( var g = 0; g < shaped.Clusters.Length; g++ )
            {
                var width = (g + 1 < shaped.Points.Length ? shaped.Points[g + 1].X : shaped.Width) - shaped.Points[g].X;
                advances[shaped.Clusters[g]] = advances.GetValueOrDefault( shaped.Clusters[g] ) + width;
            }

            var clusters = advances
                .Keys.Order( )
                .ToArray( );

            for ( var c = 0; c < clusters.Length; c++ )
            {
                var start = runStart + ( int ) clusters[c];
                var next = c + 1 < clusters.Length ? runStart + ( int ) clusters[c + 1] : end;
                var first = Array.BinarySearch( stops, start );
                if ( first < 0 )
                {
                    first = ~first;
                }

                var last = Array.BinarySearch( stops, next );
                if ( last < 0 )
                {
                    last = ~last;
                }

                for ( var g = first; g < last; g++ )
                {
                    prefix[stops[g] + 1] += advances[clusters[c]] / (last - first);
                }
            }

            grapheme = nextGrapheme;
        }

        for ( var i = 1; i < prefix.Length; i++ )
        {
            prefix[i] += prefix[i - 1];
        }

        var breaks = new LineBreakEnumerator( text );
        var lineStart = 0;
        var lastFit = 0;
        var lines = 1;
        while ( breaks.MoveNext( out var opportunity ) )
        {
            if ( prefix[opportunity.PositionMeasure] - prefix[lineStart] > 640 && lastFit > lineStart )
            {
                lineStart = lastFit;
                lines++;
            }

            lastFit = opportunity.PositionWrap;
            if ( opportunity.Required && lastFit < text.Length )
            {
                lineStart = lastFit;
                lines++;
            }
        }

        return (lines, glyphs);
    }

    public TextResult Run( )
    {
        foreach ( var sample in new[] { "a\u0301", "👩‍👩‍👧‍👦", "🇩🇪" } )
        {
            Benchmark.Require( StringInfo
                .ParseCombiningCharacters( sample )
                .SequenceEqual( new[] { 0 } ), "no caret inside an extended grapheme" );
        }

        Benchmark.Require( StringInfo
            .ParseCombiningCharacters( "a\u0301b" )
            .SequenceEqual( new[] { 0, 2 } ), "combining-mark caret offsets" );

        var phrase = "SharpMarker office café — ملاحظات 🙂 notes wrap at words. ";
        var text = string.Concat( Enumerable.Repeat( phrase, 24 ) );
        text = text[..1000];
        var layout = Layout( text );
        var p95 = Benchmark.P95( ( ) => layout = Layout( text ) );
        Benchmark.Require( layout is { Glyphs: > 0, Lines: > 1 }, "paragraph is shaped and wrapped" );
        var fallback = For( 'ا' );
        Benchmark.Require( _primary.Font.GetGlyph( 'ا' ) == 0 && fallback.Font.GetGlyph( 'ا' ) != 0,
            "font fallback covers an Arabic glyph absent from the primary font" );

        foreach ( var sample in new[] { "a\u0301", "👩‍👩‍👧‍👦", "🇩🇪" } )
        {
            Benchmark.Require( Layout( sample )
                                   .Glyphs >
                               0, "grapheme sample shapes under native HarfBuzz" );
        }

        return new( text.Length, p95, layout.Lines, layout.Glyphs, fallback.Typeface.FamilyName, true,
            p95 < 2 );
    }

    public void Dispose( )
    {
        foreach ( var face in _faces.Values )
        {
            face.Dispose( );
        }

        _primary.Dispose( );
    }
}
