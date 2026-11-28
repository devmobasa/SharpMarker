using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>What a painter's pressure images and their scratch surface hold from one frame to the next, and what nothing else may touch.</summary>
public sealed class PressureRasterLifecycleTests
{
    private const float Scale = 5f / 3f;

    private static readonly AssetId Desktop = new( new string( 'c', 64 ) );

    [Fact]
    public void ARemovedStrokeLetsGoOfItsRaster( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = PressureRepaintTests.Composer( text, StrokeHalo.Off );
        using var target = PressureRepaintTests.Target( Scale );

        composer.Render( target, PressureRepaintTests.Frame( [PressureRepaintTests.Ink( 1 )] ), PressureRepaintTests.View, Scale );
        var kept = composer.CacheUsage.PressureRasters;
        composer.Render( target, PressureRepaintTests.Frame( [] ), PressureRepaintTests.View, Scale );

        Assert.Equal( 1, kept.Entries );
        Assert.Equal( new CacheUsage( 0, 0 ), composer.CacheUsage.PressureRasters );
    }

    [Fact]
    public void AFrameThatRasterizesNothingLetsGoOfTheScratchSurface( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = PressureRasterTests.Output( );
        var document = PressureRasterTests.Document( PressureRepaintTests.Ink( 1 ) );

        PressureRasterTests.PaintDamaged( painter, output, document );
        var held = painter.PressureScratchBytes;
        PressureRasterTests.PaintDamaged( painter, output, document );

        Assert.Equal( PressureRasterTests.Info( output ).BytesSize64, held );
        Assert.Equal( 0, painter.PressureScratchBytes );
    }

    [Fact]
    public void AnAbandonedFrameDoesNotCountItsReuseForTheNext( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = PressureRasterTests.Output( );
        var document = PressureRasterTests.Document( PressureRepaintTests.Ink( 1 ) );
        PressureRasterTests.PaintDamaged( painter, output, document );

        PressureRasterTests.PaintDamaged( painter, output, document, endFrame: false );
        painter.AbandonFrame( );
        PressureRasterTests.PaintDamaged( painter, output, document, PressureRepaintTests.View with { Zoom = 1.25f } );

        Assert.Equal( 2, painter.PressureRasterBuilds );
        Assert.False( painter.ReusedPressureRasters );
    }

    [Fact]
    public void AFrameSaysWhetherItReusedAKeptImage( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = PressureRasterTests.Output( );
        var document = PressureRasterTests.Document( PressureRepaintTests.Ink( 1 ) );

        PressureRasterTests.PaintDamaged( painter, output, document );
        var built = painter.ReusedPressureRasters;
        PressureRasterTests.PaintDamaged( painter, output, document );
        var reused = painter.ReusedPressureRasters;
        PressureRasterTests.PaintDamaged( painter, output, document, PressureRepaintTests.View with { Zoom = 1.25f } );

        Assert.False( built );
        Assert.True( reused );
        Assert.False( painter.ReusedPressureRasters );
    }

    [Fact]
    public void AnAbandonedFrameLetsTheNextFrameThatRasterizesNothingReleaseTheScratch( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = PressureRasterTests.Output( );

        PressureRasterTests.PaintDamaged( painter, output, PressureRasterTests.Document( PressureRepaintTests.Ink( 1 ) ), endFrame: false );
        painter.AbandonFrame( );
        PressureRasterTests.PaintDamaged( painter, output, PressureRasterTests.Document( ) );

        Assert.Equal( 1, painter.PressureRasterBuilds );
        Assert.Equal( 0, painter.PressureScratchBytes );
    }

    /// <summary>
    /// Auto halos over a frozen desktop borrow its pixels through a callback, which here paints another, overlapping stroke in red with the
    /// same painter. A halo looked up while the scratch is in use would let that paint fill its own image on the same surface, over the stroke
    /// being filled; and the callback leaves the painter's paint red, which the fill must not take for the stroke's ink. The second paint
    /// lays the kept image down.
    /// </summary>
    [Fact]
    public void APaintFromAnImageCallbackLeavesTheStrokeBeingFilledAlone( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var reference = PressureRasterTests.Output( );
        using var built = PressureRasterTests.Output( );
        using var kept = PressureRasterTests.Output( );
        using var nested = PressureRasterTests.Output( );
        var view = PressureRepaintTests.View with { Frozen = new( Desktop, true ) };
        var auto = InkColors.For( ColorProfile.Normal, StrokeHalo.Auto );
        var outer = PressureRasterTests.Document( PressureRepaintTests.Ink( .5f ) );
        var reentering = false;
        var reentries = 0;
        ShapePainter? painter = null;

        using var baseline = new ShapePainter( text, borrowedImages: _ => null ) { Colors = auto };
        baseline.PaintOver( Backdrop.Live, view );
        PressureRasterTests.PaintDamaged( baseline, reference, outer, view );

        using ( painter = new ShapePainter( text, borrowedImages: Borrowed ) { Colors = auto } )
        {
            painter.PaintOver( Backdrop.Live, view );
            PressureRasterTests.PaintDamaged( painter, built, outer, view );
            PressureRasterTests.PaintDamaged( painter, kept, outer, view );

            // Each paint's callback fills a new red stroke; the outer stroke is rasterized once.
            Assert.Equal( 3, painter.PressureRasterBuilds );
        }

        Assert.Equal( 2, reentries );
        Assert.True( Pixels( reference ).AsSpan( ).SequenceEqual( Pixels( built ) ), "The stroke's image must not show what the callback painted." );
        Assert.True( Pixels( reference ).AsSpan( ).SequenceEqual( Pixels( kept ) ), "The kept image must show the stroke's own ink." );

        SKImage? Borrowed( AssetId _ )
        {
            if ( !reentering && reentries < 2 )
            {
                reentering = true;
                reentries++;

                // A new red stroke each time, so the nested paint fills an image of its own rather than reusing a kept one.
                var red = PressureRepaintTests.Ink( 1, shift: 10 );
                var inner = PressureRasterTests.Document( red with { Style = red.Style with { Stroke = new( 255, 0, 0 ) } } );
                PressureRasterTests.PaintDamaged( painter!, nested, inner, view, endFrame: false );
                reentering = false;
            }

            return null;
        }
    }

    private static byte[] Pixels( SKSurface output )
    {
        using var image = output.Snapshot( );
        using var bitmap = SKBitmap.FromImage( image );

        return bitmap.Bytes;
    }
}
