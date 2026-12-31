using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Avalonia.Media.TextFormatting.Unicode;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Wayscriber.Domain;
using Wayscriber.Foundation;
using UnicodeScript = Avalonia.Media.TextFormatting.Unicode.Script;

namespace Wayscriber.Rendering;

/// <summary>Owner-thread HarfBuzz runs, UAX14 line breaks and extended-grapheme caret stops. Paragraph BiDi levels drive shaping and visual carets.</summary>
public sealed partial class SkiaTextLayoutEngine : ITextLayoutEngine, IDisposable
{
    internal readonly record struct TextKey( string Text, TextStyle Style, float? Wrap, string? Language = null );

    /// <param name="Outline">The run as a path, made only for an engine that outlines its text.</param>
    private sealed record Run( SKTextBlob Blob, float X, float Y, Rect2? Ink, SKPath? Outline ) : IDisposable
    {
        public void Dispose( )
        {
            Blob.Dispose( );
            Outline?.Dispose( );
        }
    }

    private sealed record Entry( TextLayout Layout, ImmutableArray<Run> Runs, Rect2 Ink ) : IDisposable
    {
        public void Dispose( )
        {
            foreach ( var run in Runs )
            {
                run.Dispose( );
            }
        }
    }

    private sealed record Segment( int Start, int End, SKFont Font, SKShaper.Result Shaped, sbyte Level = 0 ) : IDisposable
    {
        internal float[] GlyphAdvances { get; init; } = [];

        public void Dispose( ) => Font.Dispose( );
    }

    private readonly record struct FaceKey( string Family, int Weight, bool Italic, int Codepoint, string? Language );

    private readonly record struct ScriptFaceKey( string Family, int Weight, bool Italic, UnicodeScript Script, string? Language );

    private sealed class FaceEntry( SKTypeface face, bool owned, Action retired ) : IDisposable
    {
        internal SKTypeface Face { get; } = face;

        internal SKFont GlyphProbe { get; } = new( face );

        internal SKShaper? Shaper { get; } = face.GlyphCount == 0 ? null : new( face );

        public void Dispose( )
        {
            retired( );
            Shaper?.Dispose( );
            GlyphProbe.Dispose( );
            if ( owned )
            {
                Face.Dispose( );
            }
        }
    }

    /// <summary>Draws text as paths, for a format that would otherwise name a font: SVG.</summary>
    public bool OutlinesText { get; init; }

    /// <summary>Whether a glyph had no outline, as a colour emoji has none: its run stays a text blob, which only a raster shows faithfully.</summary>
    internal bool MissedOutline { get; private set; }

    /// <summary>Forgets a missed outline, for a new page.</summary>
    internal void ForgetMissedOutline( ) => MissedOutline = false;

    private readonly NativeCache<nint, FaceEntry> _faces = new( 256 * 1024 );

    private readonly Dictionary<FaceKey, nint> _faceLookup = [];

    private readonly Dictionary<ScriptFaceKey, nint> _scriptFaceLookup = [];

    public CacheUsage FaceUsage => _faces.Usage;

    private readonly RenderOwner _owner = new( );

    private readonly SKTypeface? _fixture;

    private readonly SKTypeface? _fallbackFixture;

    /// <summary>Fallback resolutions made after cache misses, including fixture resolutions.</summary>
    internal int FallbackMatches { get; private set; }

    internal Action<long>? DirectionalCaretComparisonObserver { get; set; }

    private readonly NativeCache<TextKey, Entry> _cache;

    private readonly HashSet<TextKey> _frameKeys = [];

    private static readonly IReadOnlySet<TextKey> NoKeys = new HashSet<TextKey>( );

    public SkiaTextLayoutEngine( ReadOnlyMemory<byte>? primaryFont = null, long budget = 8 * 1024 * 1024, ReadOnlyMemory<byte>? fallbackFont = null )
    {
        if ( budget <= 0 )
        {
            throw new ArgumentOutOfRangeException( nameof( budget ) );
        }

        _cache = new( budget );
        if ( primaryFont is { } bytes )
        {
            _fixture = LoadFixture( bytes, nameof( primaryFont ) );
        }

        using var guard = new FailureGuard<SKTypeface>( _fixture );
        if ( fallbackFont is { } fallbackBytes )
        {
            _fallbackFixture = LoadFixture( fallbackBytes, nameof( fallbackFont ) );
        }

        guard.Keep( );
    }

    public CacheUsage Usage => _cache.Usage;

    private static SKTypeface LoadFixture( ReadOnlyMemory<byte> bytes, string argument )
    {
        using var data = SKData.CreateCopy( bytes.Span );
        var face = SKTypeface.FromData( data );
        if ( face is null )
        {
            throw new ArgumentException( "Invalid font bytes.", argument );
        }

        return face;
    }
}
