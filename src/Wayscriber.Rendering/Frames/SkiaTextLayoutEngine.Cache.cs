using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Avalonia.Media.TextFormatting.Unicode;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Wayscriber.Domain;
using Wayscriber.Rendering.Bidi;
using UnicodeScript = Avalonia.Media.TextFormatting.Unicode.Script;

namespace Wayscriber.Rendering;

public sealed partial class SkiaTextLayoutEngine
{
    internal void BeginFrame( ) => _frameKeys.Clear( );

    internal IReadOnlySet<TextKey> DocumentKeys( ) => _frameKeys.Count == 0 ? NoKeys : new HashSet<TextKey>( _frameKeys );

    /// <summary>Whether the text laid out since the frame began is exactly these keys, so their owner can keep the set it holds.</summary>
    internal bool HasLaidOutExactly( IReadOnlySet<TextKey> keys )
    {
        if ( keys.Count != _frameKeys.Count )
        {
            return false;
        }

        foreach ( var key in _frameKeys )
        {
            if ( !keys.Contains( key ) )
            {
                return false;
            }
        }

        return true;
    }

    internal void Retire( TextKey key ) => _cache.Remove( key );

    public TextLayout Layout( string text, TextStyle style, float? wrapWidth ) => Layout( text, style, wrapWidth, null );

    /// <summary>Explicit chrome-only BCP-47 hint; document callers keep the three-argument invariant path.</summary>
    public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language ) => Get( new( text, style, wrapWidth, language ) ).Layout;

    internal void Draw( SKCanvas canvas, string text, TextStyle style, float? wrap, Point2 position, SKPaint paint, string? language = null )
    {
        foreach ( var run in Get( new( text, style, wrap, language ) )
                     .Runs )
        {
            MissedOutline |= OutlinesText && run.Outline is null;
            DrawRun( canvas, run, position, paint );
        }
    }

    private static void DrawRun( SKCanvas canvas, Run run, Point2 position, SKPaint paint )
    {
        var x = position.X + run.X;
        var y = position.Y + run.Y;
        if ( run.Outline is not { } outline )
        {
            canvas.DrawText( run.Blob, x, y, paint );

            return;
        }

        using ( new CanvasScope( canvas ) )
        {
            canvas.Translate( x, y );
            canvas.DrawPath( outline, paint );
        }
    }

    internal Rect2 InkBounds( string text, TextStyle style, float? wrap ) => Get( new( text, style, wrap ) ).Ink;

    internal void Trim( ) => _cache.Trim( );

    private Entry Get( TextKey key )
    {
        _owner.Check( );
        _frameKeys.Add( key );
        if ( string.IsNullOrWhiteSpace( key.Style.Family ) ||
             !float.IsFinite( key.Style.Size ) ||
             key.Style.Size <= 0 ||
             key.Wrap is { } width && (!float.IsFinite( width ) || width <= 0) )
        {
            throw new ArgumentException( "Invalid text layout settings." );
        }

        if ( _cache.TryGet( key, out var cached ) )
        {
            return cached;
        }

        var entry = Build( key );
        var bytes = key.Text.Length * 32L + entry.Runs.Length * 256L + 128 + DirectionalBytes( entry.Layout );
        _cache.Put( key, entry, bytes );

        return entry;
    }

    private const int SpanBytes = 24;

    private const int AlternateCaretBytes = 16;

    private static long DirectionalBytes( TextLayout layout ) => layout.Lines.Sum( line =>
        ( long ) line.Spans.Length * SpanBytes + ( long ) line.AlternateCarets.Length * AlternateCaretBytes );

    private const int MaximumFaceLookupEntries = 4096;

    private FaceEntry Face( TextStyle style, string? language, int codepoint = 0 )
    {
        var script = codepoint == 0 ? UnicodeScript.Common : new Codepoint( ( uint ) codepoint ).Script;
        var concreteScript = codepoint != 0 && IsConcreteScript( script );
        var scriptKey = concreteScript ? new ScriptFaceKey( style.Family, style.Weight, style.Italic, script, language ) : default;
        if ( concreteScript && TryGetScriptFace( scriptKey, codepoint, out var scriptCached ) )
        {
            return scriptCached;
        }

        var key = new FaceKey( style.Family, style.Weight, style.Italic, codepoint, language );
        if ( _faceLookup.TryGetValue( key, out var id ) && _faces.TryGet( id, out var cached ) )
        {
            return cached;
        }

        using var fontStyle = new SKFontStyle( style.Weight, 5, style.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright );
        var face = ResolveFace( style, fontStyle, codepoint, language );

        face ??= SKTypeface.Default;
        var ownsFace = !ReferenceEquals( face, _fixture ) && !ReferenceEquals( face, _fallbackFixture ) && !ReferenceEquals( face, SKTypeface.Default );
        var resolved = face.Handle;
        if ( _faces.TryGet( resolved, out var shared ) )
        {
            if ( !ReferenceEquals( face, shared.Face ) && ownsFace )
            {
                face.Dispose( );
            }

            CacheResolution( key, scriptKey, concreteScript, codepoint, shared, resolved );

            return shared;
        }

        var entry = new FaceEntry( face, ownsFace, ClearFaceLookups );
        _faces.Put( resolved, entry, 1024 );
        CacheResolution( key, scriptKey, concreteScript, codepoint, entry, resolved );

        return entry;
    }

    private bool TryGetScriptFace( ScriptFaceKey key, int codepoint, out FaceEntry entry )
    {
        if ( _scriptFaceLookup.TryGetValue( key, out var id ) && _faces.TryGet( id, out var cached ) && cached.GlyphProbe.GetGlyph( codepoint ) != 0 )
        {
            entry = cached;

            return true;
        }

        entry = null!;

        return false;
    }

    private void CacheResolution( FaceKey key, ScriptFaceKey scriptKey, bool concreteScript, int codepoint, FaceEntry entry, nint resolved )
    {
        if ( concreteScript && entry.GlyphProbe.GetGlyph( codepoint ) != 0 && !HasLiveScriptFace( scriptKey ) )
        {
            if ( _scriptFaceLookup.Count >= MaximumFaceLookupEntries )
            {
                _scriptFaceLookup.Clear( );
            }

            _scriptFaceLookup[scriptKey] = resolved;

            return;
        }

        if ( _faceLookup.Count >= MaximumFaceLookupEntries )
        {
            _faceLookup.Clear( );
        }

        _faceLookup[key] = resolved;
    }

    private bool HasLiveScriptFace( ScriptFaceKey key ) =>
        _scriptFaceLookup.TryGetValue( key, out var id ) && _faces.TryGet( id, out _ );

    private void ClearFaceLookups( )
    {
        _faceLookup.Clear( );
        _scriptFaceLookup.Clear( );
    }

    private static bool IsConcreteScript( UnicodeScript script ) =>
        script is not (UnicodeScript.Common or UnicodeScript.Inherited or UnicodeScript.Unknown);

    private SKTypeface Primary( TextStyle style, string? language ) => Face( style, language ).Face;

    private static int Codepoint( string text, int index ) => Rune.DecodeFromUtf16( text.AsSpan( index ), out var rune, out _ ) ==
                                                              System.Buffers.OperationStatus.Done
        ? rune.Value
        : Rune.ReplacementChar.Value;

    private List<Segment> Shape( string text, TextStyle style, string? language, sbyte[]? levels = null )
    {
        var segments = new List<Segment>( );
        var stops = StringInfo.ParseCombiningCharacters( text );
        var primary = Primary( style, language );
        using var primaryFont = new SKFont( primary, style.Size );
        try
        {
            var index = 0;
            while ( index < stops.Length )
            {
                var start = stops[index];
                var codepoint = Codepoint( text, start );
                var usePrimary = primaryFont.GetGlyph( codepoint ) != 0;
                var entry = usePrimary ? Face( style, language ) : Face( style, language, codepoint );
                if ( entry.Shaper is not { } shaper )
                {
                    index++;

                    continue;
                }

                var face = entry.Face;
                var font = new SKFont( face, style.Size )
                {
                    Hinting = SKFontHinting.None,
                    Edging = SKFontEdging.Antialias,
                    Subpixel = true,
                    LinearMetrics = true,
                    Embolden = usePrimary && _fixture is not null && style.Weight >= 600,
                    SkewX = usePrimary && _fixture is not null && style.Italic ? -0.2f : 0
                };

                var level = levels?[start] ?? 0;
                var script = levels is null ? UnicodeScript.Common : new Codepoint( ( uint ) codepoint ).Script;
                var endIndex = index + 1;
                while ( endIndex < stops.Length &&
                        HasMatchingRunProperties( text, stops[endIndex], levels, level, script ) &&
                        font.GetGlyph( Codepoint( text, stops[endIndex] ) ) != 0 &&
                        (primaryFont.GetGlyph( Codepoint( text, stops[endIndex] ) ) != 0) == usePrimary )
                {
                    endIndex++;
                }

                var end = endIndex < stops.Length ? stops[endIndex] : text.Length;

                try
                {
                    using var buffer = new HarfBuzzSharp.Buffer( );
                    buffer.AddUtf16( text.AsSpan( start, end - start ) );
                    buffer.GuessSegmentProperties( );
                    if ( language is not null )
                    {
                        buffer.Language = new Language( language );
                    }

                    buffer.Direction = (level & 1) == 0 ? Direction.LeftToRight : Direction.RightToLeft;
                    var shaped = shaper.Shape( buffer, font );
                    var advances = DirectionalGlyphAdvances( buffer, shaped, levels is not null );
                    segments.Add( new( start, end, font, shaped, level ) { GlyphAdvances = advances } );
                }
                catch
                {
                    font.Dispose( );

                    throw;
                }

                index = endIndex;
            }

            return segments;
        }
        catch
        {
            foreach ( var segment in segments )
            {
                segment.Dispose( );
            }

            throw;
        }
    }

    private static float[] DirectionalGlyphAdvances( HarfBuzzSharp.Buffer buffer, SKShaper.Result shaped, bool directional )
    {
        if ( !directional )
        {
            return [];
        }

        var positions = buffer.GlyphPositions;
        var total = positions.Sum( position => position.XAdvance );
        var scale = total == 0 ? 0 : shaped.Width / total;

        return positions
            .Select( position => position.XAdvance * scale )
            .ToArray( );
    }

    private static bool HasMatchingRunProperties( string text, int index, sbyte[]? levels, sbyte level, UnicodeScript script )
    {
        if ( levels is null )
        {
            return true;
        }

        return levels[index] == level && CanShareScript( text, index, script );
    }

    private static bool CanShareScript( string text, int index, UnicodeScript script )
    {
        var next = new Codepoint( ( uint ) Codepoint( text, index ) ).Script;

        return next == script || next is UnicodeScript.Common or UnicodeScript.Inherited;
    }

    private float[] Advances( string text, TextStyle style, string? language, BidiParagraph? bidi )
    {
        var segments = Shape( text, style, language, bidi?.Levels );
        var widths = new float[text.Length + 1];
        try
        {
            foreach ( var segment in segments )
            {
                var shaped = segment.Shaped;
                for ( var index = 0; index < shaped.Clusters.Length; index++ )
                {
                    var end = index + 1 < shaped.Points.Length ? shaped.Points[index + 1].X : shaped.Width;
                    var advance = end - shaped.Points[index].X;
                    if ( segment.GlyphAdvances.Length > 0 )
                    {
                        advance = segment.GlyphAdvances[index];
                    }

                    widths[Math.Min( text.Length, segment.Start + ( int ) shaped.Clusters[index] + 1 )] += advance;
                }
            }

            for ( var index = 1; index < widths.Length; index++ )
            {
                widths[index] += widths[index - 1];
            }

            return widths;
        }
        finally
        {
            foreach ( var segment in segments )
            {
                segment.Dispose( );
            }
        }
    }

    private IEnumerable<(string Text, int Offset, bool SoftWrap, BidiParagraph? Bidi, int ParagraphStart)> Lines( TextKey key )
    {
        var offset = 0;
        foreach ( var paragraph in Paragraphs( key.Text ) )
        {
            offset = paragraph.Offset;
            var text = paragraph.Text;
            var bidi = BidiParagraph.Resolve( text );
            if ( key.Wrap is not { } maximum || text.Length == 0 )
            {
                yield return (text, offset, false, bidi, 0);

                continue;
            }

            var start = 0;
            var opportunities = new List<LineBreak>( );
            var breaks = new LineBreakEnumerator( text );
            while ( breaks.MoveNext( out var opportunity ) )
            {
                opportunities.Add( opportunity );
            }

            var advances = Advances( text, key.Style, key.Language, bidi );
            var stops = StringInfo
                .ParseCombiningCharacters( text )
                .Append( text.Length )
                .ToArray( );

            // Lines only move forward, so the break opportunities before a line's start are passed once, not scanned again for every line.
            var next = 0;
            while ( start < text.Length )
            {
                var end = text.Length;
                if ( advances[^1] - advances[start] > maximum )
                {
                    end = start;
                    while ( next < opportunities.Count && opportunities[next].PositionWrap <= start )
                    {
                        next++;
                    }

                    for ( var index = next; index < opportunities.Count; index++ )
                    {
                        var opportunity = opportunities[index];
                        if ( advances[opportunity.PositionMeasure] - advances[start] > maximum )
                        {
                            break;
                        }

                        end = opportunity.PositionWrap;
                    }

                    if ( end == start )
                    {
                        var found = Array.BinarySearch( stops, start );
                        var stopIndex = found < 0 ? ~found : found + 1;
                        end = stops[Math.Min( stops.Length - 1, stopIndex )];
                        while ( stopIndex + 1 < stops.Length && advances[stops[stopIndex + 1]] - advances[start] <= maximum )
                        {
                            end = stops[++stopIndex];
                        }
                    }
                }

                yield return (text[start..end], offset + start, end < text.Length, bidi, start);
                start = end;
            }
        }
    }

    private static IEnumerable<(string Text, int Offset)> Paragraphs( string text )
    {
        var start = 0;
        for ( var i = 0; i < text.Length; i++ )
        {
            if ( text[i] is '\n' or '\r' or '\u2028' or '\u2029' or '\u0085' or '\v' or '\f' )
            {
                yield return (text[start..i], start);
                if ( text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n' )
                {
                    i++;
                }

                start = i + 1;
            }
        }

        yield return (text[start..], start);
    }

    private static void TrimWrapSpace( ImmutableArray<TextLine>.Builder lines, bool softWrap, ref float width )
    {
        var line = lines[^1];
        var trailing = line.Text.Length -
                       line.Text.TrimEnd( ).Length;

        if ( !softWrap || trailing == 0 || line.Carets.Length <= trailing )
        {
            return;
        }

        width = line.Carets[^(trailing + 1)].X;
        var visibleWidth = width;
        lines[^1] = line with
        {
            Carets = line
                .Carets.Select( caret => caret with { X = MathF.Min( caret.X, visibleWidth ) } )
                .ToImmutableArray( )
        };
    }
}
