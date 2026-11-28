using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Renders each frame incrementally beside a fresh full render, checks they agree and answers the area the incremental frame damaged. A
/// partial clip may smooth a shape's edge a level differently, as the golden tests allow; a pixel left stale differs by far more.
/// </summary>
internal sealed class IncrementalFrames : IDisposable
{
    /// <summary>The channel difference a smoothed edge may show under another clip, as the golden tests allow.</summary>
    private const int SmoothingTolerance = 3;

    private readonly SkiaTextLayoutEngine _text = new( ComposerTests.Font( ) );

    private readonly SkiaTextLayoutEngine _referenceText = new( ComposerTests.Font( ) );

    private readonly SKBitmap _target;

    private readonly SKBitmap _expected;

    private readonly FrameComposer _composer;

    private readonly float _scale;

    private readonly Size2 _output;

    /// <summary>Frames of an output <paramref name="width"/> × <paramref name="height"/> large, drawn at <paramref name="scale"/>.</summary>
    internal IncrementalFrames( int width, int height, float scale = 1 )
    {
        var device = new SKImageInfo( ( int ) MathF.Round( width * scale ), ( int ) MathF.Round( height * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );
        _target = new( device );
        _expected = new( device );
        _composer = new( _text, decodedAssets: _ => null );
        _scale = scale;
        _output = new( width, height );
    }

    /// <summary>The regions the last frame damaged, in device pixels.</summary>
    internal ImmutableArray<Rect2> Regions { get; private set; } = [];

    internal float Render( Scenario s ) => Render( s.App.Build( ), s.App.State.Viewport );

    internal float Render( ImmutableArray<DisplayNode> frame, Viewport? viewport = null )
    {
        viewport ??= new( _output );
        var result = _composer.Render( _target, frame, viewport, _scale );
        using ( var reference = new FrameComposer( _referenceText, decodedAssets: _ => null ) )
        {
            reference.Render( _expected, frame, viewport, _scale, forceFull: true );
        }

        Assert.Equal( 0, Differing( _expected, _target ) );
        Regions = result.Regions;

        return Regions.Sum( region => region.Width * region.Height );
    }

    private static int Differing( SKBitmap expected, SKBitmap actual )
    {
        var a = expected.GetPixelSpan( );
        var b = actual.GetPixelSpan( );
        var differing = 0;
        for ( var index = 0; index < a.Length; index++ )
        {
            if ( Math.Abs( a[index] - b[index] ) > SmoothingTolerance )
            {
                differing++;
            }
        }

        return differing;
    }

    public void Dispose( )
    {
        _composer.Dispose( );
        _target.Dispose( );
        _expected.Dispose( );
        _text.Dispose( );
        _referenceText.Dispose( );
    }
}
