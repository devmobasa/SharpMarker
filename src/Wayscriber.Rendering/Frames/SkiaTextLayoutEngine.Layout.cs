using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Avalonia.Media.TextFormatting.Unicode;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Wayscriber.Domain;
using Wayscriber.Rendering.Bidi;

namespace Wayscriber.Rendering;

public sealed partial class SkiaTextLayoutEngine
{
    private Entry Build( TextKey key )
    {
        var lines = ImmutableArray.CreateBuilder<TextLine>( );
        var runs = ImmutableArray.CreateBuilder<Run>( );
        var primary = Primary( key.Style, key.Language );
        using var metricsFont = new SKFont( primary, key.Style.Size ) { Hinting = SKFontHinting.None, LinearMetrics = true };

        var metrics = metricsFont.Metrics;
        var height = MathF.Max( key.Style.Size, metrics.Descent - metrics.Ascent + metrics.Leading );
        var maximumWidth = 0f;
        var top = 0f;
        var rowRuns = new List<(int Start, int End, float Width)>( );
        try
        {
            foreach ( var line in Lines( key ) )
            {
                var runStart = runs.Count;
                var directionalText = line.Bidi is not null && line.SoftWrap ? line.Text.TrimEnd( ) : line.Text;
                var levels = line.Bidi?.LineLevels( directionalText, line.ParagraphStart );
                var segments = Shape( directionalText, key.Style, key.Language, levels );
                if ( line.Bidi is not null )
                {
                    BidiParagraph.Reorder( segments, segment => segment.Level );
                }

                var ascent = MathF.Min( metrics.Ascent, segments.Count == 0 ? metrics.Ascent : segments.Min( segment => segment.Font.Metrics.Ascent ) );
                var descent = MathF.Max( metrics.Descent, segments.Count == 0 ? metrics.Descent : segments.Max( segment => segment.Font.Metrics.Descent ) );
                var lineHeight = MathF.Max( height, descent - ascent + metrics.Leading );
                var lineTop = top;
                var baseline = top - ascent;
                top += lineHeight;
                var advances = new Dictionary<int, float>( );
                var directionalCarets = line.Bidi is null ? null :
                    new DirectionalCarets( line.Text, line.Offset, line.Bidi.BaseLevel, line.SoftWrap );
                var directionalRuns = directionalCarets is null ? null : new List<(Segment Segment, float Origin)>( segments.Count );
                var width = 0f;
                try
                {
                    foreach ( var segment in segments )
                    {
                        var shaped = segment.Shaped;
                        directionalRuns?.Add( (segment, width) );

                        AddRun( runs, segment, width, baseline );

                        for ( var index = 0; index < shaped.Clusters.Length; index++ )
                        {
                            var cluster = segment.Start + ( int ) shaped.Clusters[index];
                            var nextX = index + 1 < shaped.Points.Length ? shaped.Points[index + 1].X : shaped.Width;
                            advances[cluster] = advances.GetValueOrDefault( cluster ) + nextX - shaped.Points[index].X;
                        }

                        width += shaped.Width;
                    }

                    if ( directionalRuns is not null )
                    {
                        foreach ( var (segment, origin) in directionalRuns.OrderBy( item => item.Segment.Start ) )
                        {
                            directionalCarets!.Add( segment.Start, segment.End, segment.Level, segment.Shaped, segment.GlyphAdvances, origin );
                        }
                    }

                    var carets = LogicalCarets( line.Text, line.Offset, advances );

                    if ( directionalCarets is null )
                    {
                        lines.Add( new( line.Text, line.Offset, baseline, carets, lineTop, lineHeight ) );
                        TrimWrapSpace( lines, line.SoftWrap, ref width );
                    }
                    else
                    {
                        var directionalLine = directionalCarets.Build( baseline, lineTop, lineHeight );
                        lines.Add( directionalLine );
                        ReportDirectionalCaretComparisons( directionalCarets );
                    }

                    maximumWidth = MathF.Max( maximumWidth, width );
                    rowRuns.Add( (runStart, runs.Count, width) );
                }
                finally
                {
                    foreach ( var segment in segments )
                    {
                        segment.Dispose( );
                    }
                }
            }

            maximumWidth = MathF.Max( maximumWidth, key.Wrap ?? 0 );
            AlignLines( lines, rowRuns, runs, maximumWidth, key.Style.Align );

            Rect2? ink = null;
            foreach ( var run in runs )
            {
                if ( run.Ink is { } box )
                {
                    var placed = box.Translate( new( run.X, run.Y ) );
                    ink = ink is { } previous ? previous.Union( placed ) : placed;
                }
            }

            return new( new( new( maximumWidth, top ), lines.ToImmutable( ) ), runs.ToImmutable( ), ink ?? new Rect2( 0, 0, maximumWidth, top ) );
        }
        catch
        {
            foreach ( var run in runs )
            {
                run.Dispose( );
            }

            throw;
        }
    }

    private void AddRun( ImmutableArray<Run>.Builder runs, Segment segment, float width, float baseline )
    {
        using var builder = new SKTextBlobBuilder( );
        var shaped = segment.Shaped;

        var glyphs = shaped.Codepoints
            .Select( glyph => ( ushort ) glyph )
            .ToArray( );

        builder.AddPositionedRun( glyphs, segment.Font, shaped.Points );
        var blob = builder.Build( );
        if ( blob is null )
        {
            throw new InvalidOperationException( "Shaping produced no glyph run." );
        }

        SKPath? outline = null;
        try
        {
            segment.Font.GetGlyphWidths( glyphs, out var rectangles );
            var ink = GlyphInk( rectangles, shaped.Points );
            outline = Outline( segment.Font, glyphs, rectangles, shaped.Points );
            runs.Add( new( blob, width, baseline, ink, outline ) );
        }
        catch
        {
            outline?.Dispose( );
            blob.Dispose( );

            throw;
        }
    }

    private void ReportDirectionalCaretComparisons( DirectionalCarets carets ) =>
        DirectionalCaretComparisonObserver?.Invoke( carets.AlternativeKeyComparisons );

    private static void AlignLines( ImmutableArray<TextLine>.Builder lines, List<(int Start, int End, float Width)> rowRuns,
        ImmutableArray<Run>.Builder runs, float maximumWidth, TextAlign alignment )
    {
        for ( var row = 0; row < lines.Count; row++ )
        {
            var shift = AlignmentShift( lines[row], rowRuns[row].Width, maximumWidth, alignment );
            if ( shift == 0 )
            {
                continue;
            }

            lines[row] = ShiftLine( lines[row], shift );
            ShiftRuns( runs, rowRuns[row], shift );
        }
    }

    private static float AlignmentShift( TextLine line, float width, float maximumWidth, TextAlign alignment ) => alignment switch
    {
        TextAlign.Center => (maximumWidth - width) / 2,
        TextAlign.Right when !line.RightToLeft => maximumWidth - width,
        TextAlign.Left when line.RightToLeft => maximumWidth - width,
        _ => 0
    };

    private static TextLine ShiftLine( TextLine line, float shift ) => line with
    {
        Carets = line.Carets.Select( caret => caret with { X = caret.X + shift } ).ToImmutableArray( ),
        AlternateCarets = [.. line.AlternateCarets.Select( caret => caret with { X = caret.X + shift } )],
        Spans = [.. line.Spans.Select( span => span with { Left = span.Left + shift, Right = span.Right + shift } )]
    };

    private static void ShiftRuns( ImmutableArray<Run>.Builder runs, (int Start, int End, float Width) row, float shift )
    {
        for ( var run = row.Start; run < row.End; run++ )
        {
            runs[run] = runs[run] with { X = runs[run].X + shift };
        }
    }

    private static ImmutableArray<CaretStop> LogicalCarets( string text, int offset, Dictionary<int, float> advances )
    {
        var carets = ImmutableArray.CreateBuilder<CaretStop>( );
        var stops = StringInfo
            .ParseCombiningCharacters( text )
            .Append( text.Length )
            .ToArray( );

        var clusters = advances
            .Keys.Order( )
            .Append( text.Length )
            .ToArray( );

        var x = 0f;
        for ( var index = 0; index < stops.Length; index++ )
        {
            carets.Add( new( offset + stops[index], x ) );
            if ( index + 1 < stops.Length )
            {
                var clusterIndex = Array.BinarySearch( clusters, stops[index] );
                if ( clusterIndex < 0 )
                {
                    clusterIndex = ~clusterIndex - 1;
                }

                var cluster = clusters[Math.Max( 0, clusterIndex )];
                var end = clusters[Math.Min( clusters.Length - 1, clusterIndex + 1 )];
                var firstStop = Array.BinarySearch( stops, cluster );
                firstStop = firstStop < 0 ? ~firstStop : firstStop;
                var lastStop = Array.BinarySearch( stops, end );
                lastStop = lastStop < 0 ? ~lastStop : lastStop;
                var count = lastStop - firstStop;
                x += advances.GetValueOrDefault( cluster ) / Math.Max( 1, count );
            }
        }


        return carets.ToImmutable( );
    }

    private SKPath? Outline( SKFont font, ushort[] glyphs, SKRect[] bounds, SKPoint[] positions )
    {
        if ( !OutlinesText )
        {
            return null;
        }

        using var outline = new SKPathBuilder( );
        for ( var index = 0; index < glyphs.Length; index++ )
        {
            using var glyph = font.GetGlyphPath( glyphs[index] );
            if ( glyph is null )
            {
                // CoreText returns null instead of an empty path for blank glyphs such as spaces; only inked glyphs without outlines force rasterization.
                if ( bounds[index].IsEmpty )
                {
                    continue;
                }

                return null;
            }

            outline.AddPath( glyph, positions[index].X, positions[index].Y );
        }

        return outline.Detach( );
    }

    private static Rect2? GlyphInk( SKRect[] rectangles, SKPoint[] positions )
    {
        Rect2? ink = null;
        for ( var i = 0; i < rectangles.Length; i++ )
        {
            var box = rectangles[i];
            if ( box.IsEmpty )
            {
                continue;
            }

            var point = positions[i];
            var placed = new Rect2( box.Left + point.X, box.Top + point.Y, box.Right + point.X, box.Bottom + point.Y );
            ink = ink is { } previous ? previous.Union( placed ) : placed;
        }

        return ink;
    }

    public void Dispose( )
    {
        _owner.Dispose( );
        _cache.Dispose( );
        _faces.Dispose( );
        _fixture?.Dispose( );
        _fallbackFixture?.Dispose( );
    }
}
