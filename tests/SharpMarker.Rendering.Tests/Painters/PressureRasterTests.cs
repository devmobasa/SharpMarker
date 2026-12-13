using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Committed pressure strokes kept as images of the output they are painted on.</summary>
public sealed class PressureRasterTests
{
    private const float Scale = 5f / 3f;

    /// <summary>The most an image may differ from a direct fill, in levels of any channel, as accepted for the cache.</summary>
    private const int MaximumLevels = 3;

    private const int LongInkPoints = 2000;

    /// <summary>The owner's 3840 by 2160 output at 5/3, in its own coordinates.</summary>
    private static readonly Viewport Screen = new( new( 2304, 1296 ) );

    private static readonly AssetId GrayDesktop = new( new string( 'a', 64 ) );

    private static readonly AssetId BlackDesktop = new( new string( 'b', 64 ) );

    [Fact]
    public void ACommittedStrokeRepaintedUnderTheSameViewIsRasterizedOnce( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );
        var document = Document( PressureRepaintTests.Ink( 1 ) );

        PaintDamaged( painter, output, document );
        PaintDamaged( painter, output, document );

        Assert.Equal( 1, painter.PressureRasterBuilds );
        Assert.Equal( 1, painter.PressureRasterUsage.Entries );
    }

    [Theory]
    [InlineData( "zoom" )]
    [InlineData( "halo" )]
    [InlineData( "antialiasing" )]
    [InlineData( "background" )]
    [InlineData( "stroke" )]
    public void ChangingWhatAStrokeShowsRasterizesItAgain( string change )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );
        var ink = PressureRepaintTests.Ink( 1 );
        var view = PressureRepaintTests.View;
        PaintDamaged( painter, output, Document( ink ) );

        var background = Backdrop.Live;
        switch ( change )
        {
            case "zoom":
                view = view with { Zoom = 1.25f };

                break;
            case "halo":
                painter.Colors = InkColors.For( ColorProfile.Normal, StrokeHalo.On );

                break;
            case "antialiasing":
                painter.Antialiasing = false;

                break;
            case "background":
                background = new Backdrop( new( 20, 20, 20 ), null );

                break;
            default:
                ink = ink with { Pressure = [.. ink.Pressure!.Value.Select( fraction => fraction / 2 )] };

                break;
        }

        painter.PaintOver( background, view );
        PaintDamaged( painter, output, Document( ink ), view );

        Assert.Equal( 2, painter.PressureRasterBuilds );
        Assert.Equal( 1, painter.PressureRasterUsage.Entries );
    }

    [Fact]
    public void ARasterCoversOnlyTheOutput( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );

        // At the largest zoom the ink spans about 3,200 by 800 device pixels across a 667 by 500 output.
        var view = PressureRepaintTests.View with { Zoom = Viewport.MaxZoom, Pan = new( -1000, -1000 ) };

        PaintDamaged( painter, output, Document( PressureRepaintTests.Ink( 1 ) ), view );

        Assert.Equal( 1, painter.PressureRasterBuilds );
        Assert.InRange( painter.PressureRasterUsage.Bytes, 1, Info( output ).BytesSize64 );
    }

    [Fact]
    public void KeptRastersStayWithinTheBudgetAndFramesStillEqualAFullRepaint( )
    {
        // Each image is about 264 KiB here, so two of the three strokes are kept and the third is only lent to its draw.
        const long budget = 600 * 1024;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = PressureRepaintTests.Composer( text, StrokeHalo.On, new( PressureRasters: budget ) );
        using var target = PressureRepaintTests.Target( Scale );
        var strokes = ImmutableArray.Create<Shape>( PressureRepaintTests.Ink( 1 ), PressureRepaintTests.Ink( 1, shift: 20 ),
            PressureRepaintTests.Ink( .5f, shift: 40 ) );

        for ( var frame = 0; frame < 4; frame++ )
        {
            var nodes = PressureRepaintTests.Frame( strokes.Insert( 0, PressureRepaintTests.Underneath( frame ) ) );
            composer.Render( target, nodes, PressureRepaintTests.View, Scale );
            Assert.InRange( composer.CacheUsage.PressureRasters.Bytes, 1, budget );
            Assert.Equal( 2, composer.CacheUsage.PressureRasters.Entries );
            AssertEqualsDefaultFullRepaint( text, target, nodes );
        }
    }

    [Fact]
    public void APageOrThumbnailPaintFillsPressureInkDirectly( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );
        var document = Document( PressureRepaintTests.Ink( 1 ) );

        painter.PaintDocument( output.Canvas, document, PressureRepaintTests.View, scale: Scale );
        painter.PaintDocument( output.Canvas, document, PressureRepaintTests.View, scale: Scale );

        Assert.Equal( 0, painter.PressureRasterBuilds );
    }

    [Fact]
    public void AStrokeAPreviewChangesIsFilledDirectly( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );
        var ink = PressureRepaintTests.Ink( 1 );
        var moving = new DocumentVisual( Document( ink ).Nodes, new MoveVisual( new HashSet<ShapeId> { ink.Id }, new( 3, 0 ), null ) );

        PaintDamaged( painter, output, moving );

        Assert.Equal( 0, painter.PressureRasterBuilds );
    }

    [Fact]
    public void AClipAcrossTheStrokeFillsItDirectly( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );
        output.Canvas.Save( );
        output.Canvas.ClipRect( new( 0, 0, 200 * Scale, 300 * Scale ) );

        PaintDamaged( painter, output, Document( PressureRepaintTests.Ink( 1 ) ) );
        output.Canvas.Restore( );

        Assert.Equal( 0, painter.PressureRasterBuilds );
    }

    [Fact]
    public void DamageClipsOnlyTheDrawEvenWhenTheImageMustBeBuilt( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var target = PressureRepaintTests.Target( 1 );
        using var canvas = new SKCanvas( target );
        var ink = PressurePaintingTests.Stroke( );
        var document = Document( ink );
        var view = PressureRepaintTests.View;
        var damage = new DamageRegions( );
        damage.Add( new Rect2( 180, 130, 220, 170 ) );

        using var clip = new DamageClip( damage );
        canvas.Clear( SKColors.Transparent );
        painter.PaintDamagedDocument( canvas, document, view, 1, target.Info, clip, pressurePrefix: 1 );
        painter.EndFrame( );

        Assert.Equal( SKColors.Black, target.GetPixel( 200, 150 ) );
        Assert.Equal( 0, target.GetPixel( 100, 150 ).Alpha );
        Assert.Equal( 1, painter.PressureRasterBuilds );

        var full = new DamageRegions( );
        full.Add( new Rect2( 0, 0, target.Width, target.Height ) );

        using var whole = new DamageClip( full );
        canvas.Clear( SKColors.Transparent );
        painter.PaintDamagedDocument( canvas, document, view, 1, target.Info, whole );
        painter.EndFrame( );

        Assert.Equal( SKColors.Black, target.GetPixel( 100, 150 ) );
        Assert.Equal( 1, painter.PressureRasterBuilds );

        // An external clip forces the direct fallback. Both that clip and document damage must still apply.
        canvas.Clear( SKColors.Transparent );
        canvas.ClipRect( new( 0, 0, 200, target.Height ) );
        var callerClip = canvas.DeviceClipBounds;
        painter.PaintDamagedDocument( canvas, document, view, 1, target.Info, clip, pressurePrefix: 1 );
        painter.EndFrame( );

        Assert.Equal( callerClip, canvas.DeviceClipBounds );
        Assert.Equal( SKColors.Black, target.GetPixel( 190, 150 ) );
        Assert.Equal( 0, target.GetPixel( 100, 150 ).Alpha );
        Assert.Equal( 0, target.GetPixel( 210, 150 ).Alpha );
        Assert.Equal( 1, painter.PressureRasterBuilds );
    }

    [Fact]
    public void ARedactionAboveSamplesPressureInkFilledDirectly( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var output = Output( );

        // The blur covers the whole stroke, so its sample canvas could hold the stroke's image if any canvas were taken for the output.
        var blur = RedactionPaintingTests.Shape( RedactionMode.Blur ) with
        {
            Placement = new( new( 50, 90 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 300, 140 ) )
        };

        painter.PaintOver( new Backdrop( new( 250, 250, 250 ), null ), PressureRepaintTests.View );
        PaintDamaged( painter, output, Document( PressureRepaintTests.Ink( 1 ), blur ) );

        Assert.Equal( 1, painter.RedactionUsage.Entries );
        Assert.Equal( 1, painter.PressureRasterBuilds );
    }

    [Fact]
    public void AZeroBudgetFillsPressureInkDirectly( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text, budgets: new( PressureRasters: 0 ) );
        using var output = Output( );

        PaintDamaged( painter, output, Document( PressureRepaintTests.Ink( 1 ) ) );

        Assert.Equal( 0, painter.PressureRasterBuilds );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new ShapePainter( text, budgets: new( PressureRasters: -1 ) ) );
    }

    [Theory]
    [MemberData( nameof( PressureRepaintTests.Cases ), MemberType = typeof( PressureRepaintTests ) )]
    public void AStrokeFromItsImageStaysWithinThreeLevelsOfADirectFill( float scale, StrokeHalo halo, float opacity )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var kept = PressureRepaintTests.Composer( text, halo );
        using var direct = PressureRepaintTests.Composer( text, halo, new( PressureRasters: 0 ) );
        using var fromImage = PressureRepaintTests.Target( scale );
        using var filled = PressureRepaintTests.Target( scale );
        var nodes = PressureRepaintTests.Frame( [PressureRepaintTests.Ink( opacity )] );

        kept.Render( fromImage, nodes, PressureRepaintTests.View, scale );
        direct.Render( filled, nodes, PressureRepaintTests.View, scale );

        Assert.Equal( 1, kept.CacheUsage.PressureRasters.Entries );
        Assert.Equal( 0, direct.CacheUsage.PressureRasters.Entries );
        Assert.InRange( LargestDifference( fromImage, filled ), 0, MaximumLevels );
    }

    public static TheoryData<float, StrokeHalo, float, float> LongCases( )
    {
        var cases = new TheoryData<float, StrokeHalo, float, float>( );
        foreach ( var scale in new[] { 5f / 3f, 2f } )
        {
            foreach ( var halo in new[] { StrokeHalo.Off, StrokeHalo.On, StrokeHalo.Auto } )
            {
                foreach ( var shift in new[] { 1.2f, -120f, 120f } )
                {
                    cases.Add( scale, halo, 1, shift );
                    cases.Add( scale, halo, .5f, shift );
                }
            }
        }

        return cases;
    }

    /// <summary>
    /// A 2,000-point stroke across the owner's 4K output, whole or across its left or right edge. Filled with its origin moved to the image's
    /// corner, such a stroke differed from a direct fill by up to 41 levels where its contours overlap.
    /// </summary>
    [Theory]
    [MemberData( nameof( LongCases ) )]
    public void ALongStrokeOnALargeOutputStaysWithinThreeLevelsOfADirectFill( float scale, StrokeHalo halo, float opacity, float shift )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var kept = PressureRepaintTests.Composer( text, halo );
        using var direct = PressureRepaintTests.Composer( text, halo, new( PressureRasters: 0 ) );
        using var fromImage = Target( scale );
        using var filled = Target( scale );
        var nodes = LongFrame( LongInk( opacity, shift ) );

        kept.Render( fromImage, nodes, Screen, scale );
        direct.Render( filled, nodes, Screen, scale );

        Assert.Equal( 1, kept.CacheUsage.PressureRasters.Entries );
        Assert.InRange( LargestDifference( fromImage, filled ), 0, MaximumLevels );
    }

    [Fact]
    public void KeptImagesOutrankANewOneThatDoesNotFit( )
    {
        // Each image is about 250 KiB without a halo, so two strokes are kept and the third is rasterized for each of its draws.
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text, budgets: new( PressureRasters: 600 * 1024 ) );
        using var output = Output( );
        var document = Document( PressureRepaintTests.Ink( 1 ), PressureRepaintTests.Ink( 1, shift: 20 ), PressureRepaintTests.Ink( 1, shift: 40 ) );

        for ( var frame = 0; frame < 4; frame++ )
        {
            PaintDamaged( painter, output, document );
        }

        // Before the frame ends, the third image is already gone: nothing beyond the budget outlives its draw.
        PaintDamaged( painter, output, document, endFrame: false );

        Assert.Equal( 7, painter.PressureRasterBuilds );
        Assert.Equal( 2, painter.PressureRasterUsage.Entries );
        Assert.InRange( painter.PressureRasterUsage.Bytes, 1, 600 * 1024 );
    }

    [Fact]
    public void EditingAndUndoingAStrokeShowsWhatAFullRepaintShows( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = PressureRepaintTests.Composer( text, StrokeHalo.On );
        using var target = PressureRepaintTests.Target( Scale );
        var original = PressureRepaintTests.Ink( 1 );
        var edited = original with { Pressure = [.. original.Pressure!.Value.Select( fraction => fraction / 2 )] };

        foreach ( var ink in new[] { original, edited, original } )
        {
            var nodes = PressureRepaintTests.Frame( [ink] );
            composer.Render( target, nodes, PressureRepaintTests.View, Scale );
            AssertEqualsDefaultFullRepaint( text, target, nodes );
        }

        Assert.Equal( 1, composer.CacheUsage.PressureRasters.Entries );
    }

    /// <summary>
    /// Over the live desktop, auto halos read the frozen desktop, so another one beneath changes the halo but not the backdrop. Black ink
    /// needs no halo over gray and a whole one over black, so the frame must equal a fresh one with halos off, then one with halos on.
    /// </summary>
    [Fact]
    public void AnotherFrozenDesktopBeneathRastersAnAutoHaloAgain( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = DesktopComposer( text, StrokeHalo.Auto );
        using var target = PressureRepaintTests.Target( Scale );
        var nodes = ComposerTests.Frame( [PressureRepaintTests.Ink( 1 )], backdrop: Backdrop.Live );

        foreach ( var (desktop, expected) in new[] { (GrayDesktop, StrokeHalo.Off), (BlackDesktop, StrokeHalo.On) } )
        {
            var view = PressureRepaintTests.View with { Frozen = new( desktop, true ) };
            composer.Render( target, nodes, view, Scale );
            using var reference = DesktopComposer( text, expected );
            using var full = new SKBitmap( target.Info );
            reference.Render( full, nodes, view, Scale );

            Assert.True( full
                .Bytes.AsSpan( )
                .SequenceEqual( target.Bytes ), $"Auto over this frozen desktop must look as halos {expected} do." );
        }
    }

    internal static SKSurface Output( ) =>
        SKSurface.Create( new SKImageInfo( ( int ) MathF.Round( 400 * Scale ), ( int ) MathF.Round( 300 * Scale ), SKColorType.Bgra8888, SKAlphaType.Premul ) );

    internal static DocumentVisual Document( params Shape[] shapes ) =>
        new( [.. shapes.Select( shape => new DisplayNode( new( NodeLayer.Document, "shape", 0, shape.Id ), default, NodeSpace.World, shape ) )], null );

    internal static void PaintDamaged( ShapePainter painter, SKSurface output, DocumentVisual document, Viewport? view = null, bool endFrame = true )
    {
        var info = Info( output );
        var regions = new DamageRegions( );
        regions.Add( new Rect2( 0, 0, info.Width, info.Height ) );

        using var clip = new DamageClip( regions );
        painter.PaintDamagedDocument( output.Canvas, document, view ?? PressureRepaintTests.View, Scale, info, clip );

        if ( endFrame )
        {
            painter.EndFrame( );
        }
    }

    internal static SKImageInfo Info( SKSurface output )
    {
        using var pixels = output.PeekPixels( );

        return pixels.Info;
    }

    private static void AssertEqualsDefaultFullRepaint( SkiaTextLayoutEngine text, SKBitmap target, ImmutableArray<DisplayNode> nodes )
    {
        using var fresh = PressureRepaintTests.Composer( text, StrokeHalo.On );
        using var full = new SKBitmap( target.Info );
        fresh.Render( full, nodes, PressureRepaintTests.View, Scale );

        Assert.True( full
            .Bytes.AsSpan( )
            .SequenceEqual( target.Bytes ), "A frame must equal a fresh full repaint with the default budget." );
    }

    private static SKBitmap Target( float scale ) =>
        new( ( int ) MathF.Round( Screen.Size.Width * scale ), ( int ) MathF.Round( Screen.Size.Height * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );

    private static ImmutableArray<DisplayNode> LongFrame( StrokeShape ink ) =>
        ComposerTests.Frame( [ink], board: new( 75, 123, 240 ) );

    /// <summary>Black pressure ink along a wave of 2,000 points across most of the owner's output.</summary>
    private static StrokeShape LongInk( float opacity, float shift )
    {
        var prototype = PressurePaintingTests.Stroke( );
        var points = ImmutableArray.CreateBuilder<Point2>( LongInkPoints );
        var pressure = ImmutableArray.CreateBuilder<float>( LongInkPoints );
        for ( var index = 0; index < LongInkPoints; index++ )
        {
            points.Add( new( 90 + shift + index * 1.1f, 500 + 200 * MathF.Sin( index / 20f ) ) );
            pressure.Add( .25f + .75f * (1 + MathF.Sin( index / 15f )) / 2 );
        }

        return prototype with
        {
            Points = points.MoveToImmutable( ),
            Pressure = pressure.MoveToImmutable( ),
            Style = prototype.Style with { Width = 14, Opacity = opacity }
        };
    }

    /// <summary>A composer whose frozen desktops are all mid-gray or all black.</summary>
    private static FrameComposer DesktopComposer( SkiaTextLayoutEngine text, StrokeHalo halo )
    {
        var gray = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => new SKColor( 160, 160, 160 ) );
        var black = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Black );

        return new FrameComposer( text, asset => asset == GrayDesktop ? gray : black, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
    }

    private static int LargestDifference( SKBitmap left, SKBitmap right )
    {
        var a = left.Bytes;
        var b = right.Bytes;
        var largest = 0;
        for ( var index = 0; index < a.Length; index++ )
        {
            largest = Math.Max( largest, Math.Abs( a[index] - b[index] ) );
        }

        return largest;
    }
}
