using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The colour picker scales to fit the output. On one smaller than its rows' fixed margins, as a small or heavily scaled output can be, it
/// still opens, lays every row out inside its bounds and paints, rather than failing to lay out a row turned inside out.
/// </summary>
public sealed class ColorPickerSmallOutputTests
{
    [Fact]
    public void OnASmallOutputThePickerOpensAndPaintsInsideItsBounds( )
    {
        using var pixels = new SKBitmap( 120, 100, SKColorType.Bgra8888, SKAlphaType.Premul );
        var picker = OpenAndPaint( pixels );

        Assert.False( picker.IsEmpty );
        Assert.True( pixels.GetPixel( ( int ) picker.Center.X, ( int ) picker.Center.Y ).Alpha > 0, $"The picker {picker} is not painted." );
    }

    /// <summary>Where the free area leaves the picker no height at all, it still opens, empty, and the overlay keeps painting.</summary>
    [Theory]
    [InlineData( 60, 40 )]
    [InlineData( 20, 16 )]
    public void WithNoRoomThePickerStillOpensEmpty( int width, int height )
    {
        using var pixels = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );

        Assert.True( OpenAndPaint( pixels ).IsEmpty );
    }

    /// <summary>Opens the picker on an output the size of <paramref name="pixels"/>, paints a frame and answers the picker's bounds.</summary>
    private static Rect2 OpenAndPaint( SKBitmap pixels )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario.Start( size: new( pixels.Width, pixels.Height ) );
        s.App.OpenColorPicker( );

        var frame = s.App.Build( );
        var picker = Assert.Single( frame, node => node.Payload is ColorPickerVisual ).Bounds;

        composer.Render( pixels, frame, s.App.State.Viewport, 1, forceFull: true );
        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        Assert.All( Rows( frame ), node => Assert.True( Inside( node.Bounds, picker ), $"{node.Key.Owner} {node.Bounds} is outside {picker}" ) );

        return picker;
    }

    private static IEnumerable<DisplayNode> Rows( ImmutableArray<DisplayNode> frame ) =>
        frame.Where( node => node.Key.Owner.StartsWith( "picker", StringComparison.Ordinal ) );

    private static bool Inside( Rect2 inner, Rect2 outer ) =>
        inner.Left >= outer.Left && inner.Top >= outer.Top && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;
}
