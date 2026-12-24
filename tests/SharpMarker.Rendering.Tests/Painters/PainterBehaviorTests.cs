using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PainterBehaviorTests
{
    [Fact]
    public void AnUnfocusedBlackSwatchHasAVisibleOutline( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var chip = new DisplayNode( new( NodeLayer.Chrome, "black-swatch", 0 ), new( 20, 20, 100, 62 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "Black" ) { Color = new( 0, 0, 0 ) } );

        composer.Render( target, ComposerTests.Frame( [], chip ), new( new( 400, 300 ) ) );
        Assert.True( target.GetPixel( 24, 40 )
                         .Red >
                     20 );

        Assert.Equal( SKColors.Black, target.GetPixel( 60, 40 ) );
    }

    /// <summary>A node below full opacity, as the idle toolbar's, is laid down whole at that opacity, and repainted when it changes.</summary>
    [Fact]
    public void ANodeBelowFullOpacityIsLaidDownAtIt( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var chip = new DisplayNode( new( NodeLayer.Chrome, "black-swatch", 0 ), new( 20, 20, 100, 62 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "Black" ) { Color = new( 0, 0, 0 ) } )
        { Opacity = 0.55f };

        var viewport = new Viewport( new( 400, 300 ) );

        // Black at 55% over the light board, 250 grey, leaves 45% of it.
        composer.Render( target, ComposerTests.Frame( [], chip ), viewport );
        Assert.InRange( target.GetPixel( 60, 40 )
            .Red, 106, 119 );

        composer.Render( target, ComposerTests.Frame( [], chip with { Opacity = 1 } ), viewport );
        Assert.Equal( SKColors.Black, target.GetPixel( 60, 40 ) );
    }

    /// <summary>
    /// A node drawn shifted, as chrome sliding aside from a stroke is, is painted where its offset puts it, and moving it damages both where it
    /// was and where it goes, so it leaves nothing behind.
    /// </summary>
    [Fact]
    public void ANodeIsDrawnWhereItsOffsetPutsIt( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var chip = new DisplayNode( new( NodeLayer.Chrome, "black-swatch", 0 ), new( 20, 20, 100, 62 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "Black" ) { Color = new( 0, 0, 0 ) } );

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [], chip ), viewport );
        Assert.Equal( SKColors.Black, target.GetPixel( 60, 40 ) );

        composer.Render( target, ComposerTests.Frame( [], chip with { Offset = new( 200, 150 ) } ), viewport );

        Assert.Equal( SKColors.Black, target.GetPixel( 260, 190 ) );
        Assert.Equal( 250, target.GetPixel( 60, 40 )
            .Red );
    }

    /// <summary>Overlapping nodes of one dimmed run, as an island and the controls on it, dim together instead of each over the other.</summary>
    [Fact]
    public void OverlappingDimmedNodesDimTogether( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var island = new DisplayNode( new( NodeLayer.Chrome, "island", 0 ), new( 20, 20, 120, 80 ), NodeSpace.Screen, new VeilVisual( 0, 255 ) )
        {
            Opacity = 0.55f
        };

        var control = new DisplayNode( new( NodeLayer.Chrome, "control", 0 ), new( 60, 20, 160, 80 ), NodeSpace.Screen, new VeilVisual( 0, 255 ) )
        {
            Opacity = 0.55f
        };

        // The run's layer is only as large as the run, which here reaches a node far from the first two.
        var far = control with { Key = new( NodeLayer.Chrome, "far", 0 ), Bounds = new( 300, 200, 360, 260 ) };

        composer.Render( target, ComposerTests
            .Frame( [], island )
            .Add( control )
            .Add( far ), new( new( 400, 300 ) ) );

        // Black at 55% over the 250 grey board leaves 45% of it, where the two overlap as well as where only one is.
        Assert.InRange( target.GetPixel( 40, 50 )
            .Red, 106, 119 );

        Assert.InRange( target.GetPixel( 90, 50 )
            .Red, 106, 119 );

        Assert.InRange( target.GetPixel( 140, 50 )
            .Red, 106, 119 );

        Assert.InRange( target.GetPixel( 330, 230 )
            .Red, 106, 119 );

        Assert.Equal( 250, target.GetPixel( 200, 150 )
            .Red );
    }

    [Fact]
    public void AnImageWithoutAStoredFrameIsRefusedInsteadOfInventingItsPosition( )
    {
        var asset = new AssetId( new string( 'b', 64 ) );
        var bytes = ScenePngBuilder.Image( 40, 10, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text, _ => bytes );
        var frame = ComposerTests.Frame( [], background: new ImageBackground( asset, ImageFit.Contain ) );
        using var first = new SKBitmap( 200, 200 );
        Assert.Throws<ArgumentException>( ( ) => painter.Render( first, frame, new( new( 200, 200 ) ) ) );
    }

    [Theory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    public void SwatchHoverAndPressHaveVisibleBorders( bool hovered, bool pressed )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var node = new DisplayNode( new( NodeLayer.Chrome, "swatch", 0 ), new( 20, 20, 60, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "red" ) { Color = new( 230, 20, 20 ) } );

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [], node ), viewport );

        // The chip is a centred 28 px square; its ring lies 2.5 px outside it, at x 22.5–24.5.
        var before = target.GetPixel( 23, 40 );
        var visual = ( WidgetVisual ) node.Payload;
        composer.Render( target, ComposerTests.Frame( [], node with { Payload = visual with { Hovered = hovered, Pressed = pressed } } ), viewport );
        Assert.NotEqual( before, target.GetPixel( 23, 40 ) );
    }

    [Theory]
    [InlineData( SKColorType.Rgba8888 )]
    [InlineData( SKColorType.Bgra8888 )]
    public void RasterAndWaylandByteOrdersPaintTheSameColors( SKColorType format )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var pixels = new SKBitmap( 400, 300, format, SKAlphaType.Premul );
        painter.Render( pixels, ComposerTests.Frame( [ComposerTests.Box( 80, 80, new( 210, 30, 70 ) )] ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 210, 30, 70 ), pixels.GetPixel( 100, 100 ) );
        var offset = 100 * pixels.RowBytes + 100 * 4;
        var expected = format == SKColorType.Rgba8888 ? new byte[] { 210, 30, 70, 255 } : new byte[] { 70, 30, 210, 255 };
        Assert.Equal( expected, pixels.Bytes[offset..(offset + 4)] );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CalloutNumberStaysVisibleWithNoFillOrALightFill( bool filled )
    {
        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 150 ), 0 ),
            Radius = 40,
            Number = 1,
            Style = ComposerTests.Box( 0, 0 )
                    .Style with
            {
                Fill = filled ? new Rgba( 255, 255, 0 ) : null
            }
        };

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        painter.Render( pixels, ComposerTests.Frame( [callout] ), new( new( 400, 300 ) ) );
        var labelPixels = 0;
        for ( var y = 138; y < 162; y++ )
        {
            for ( var x = 188; x < 212; x++ )
            {
                var pixel = pixels.GetPixel( x, y );
                labelPixels += filled ? pixel is { Red: < 20, Green: < 20, Blue: < 20 } ? 1 : 0 :
                    pixel.Red > pixel.Green * 2 && pixel.Red > pixel.Blue * 2 ? 1 : 0;
            }
        }

        Assert.True( labelPixels > 10, "The number must have contrasting ink inside the badge." );
    }

    [Fact]
    public void LiveInkBlocksAndTailPaintAsOneTranslatedHighlighterPath( )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 70, 80 ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                    .Style with
            {
                Width = 20,
                Opacity = 0.35f,
                Fill = null
            },
            Kind = StrokeKind.Highlighter,
            Points = [new( 0, 0 ), new( 80, 0 ), new( 80, 60 ), new( 0, 60 ), new( 0, 0 ), new( 100, 0 )]
        };

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var block = new InkBlock( stroke.Points[..3], null );
        var live = new DisplayNode( new( NodeLayer.Live, "ink", 0 ), new( 50, 60, 190, 160 ), NodeSpace.World,
            new InkVisual( stroke, block, stroke.Points[3..] ) );

        painter.Render( actual, ComposerTests
            .Frame( [], backdrop: Backdrop.Live )
            .Add( live ), viewport );

        using var reference = new FrameComposer( text );
        reference.Render( expected, ComposerTests.Frame( [stroke], backdrop: Backdrop.Live ), viewport, forceFull: true );
        Assert.Equal( expected.Bytes, actual.Bytes );
        Assert.InRange( actual.GetPixel( 120, 80 )
            .Alpha, ( byte ) 88, ( byte ) 90 );

        Assert.Equal( 0, actual.GetPixel( 10, 10 )
            .Alpha );

        Assert.Equal( 1, painter.PathUsage.Entries );
        painter.Dispose( );
        Assert.Equal( new CacheUsage( 0, 0 ), painter.PathUsage );
    }

    [Theory]
    [InlineData( ImageFit.Contain, false )]
    [InlineData( ImageFit.Cover, true )]
    [InlineData( ImageFit.Stretch, true )]
    public void ImageBackgroundFitPreservesUnderlayAndFrozenPixelsNeverCoverABoard( ImageFit fit, bool fillsCorners )
    {
        var asset = new AssetId( new string( 'b', 64 ) );
        var bytes = ScenePngBuilder.Image( 40, 10, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text, _ => bytes );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) ) { Frozen = new( asset, true ) };
        var fitted = fit switch
        {
            ImageFit.Contain => new Rect2( 0, 100, 400, 200 ),
            ImageFit.Cover => new Rect2( -400, 0, 800, 300 ),
            _ => new Rect2( 0, 0, 400, 300 )
        };

        var image = new ImageBackground( asset, fit ) { Underlay = new( 10, 20, 30 ), Frame = fitted };
        painter.Render( pixels, ComposerTests.Frame( [], background: image ), viewport );
        Assert.Equal( SKColors.Red, pixels.GetPixel( 200, 150 ) );
        Assert.Equal( fillsCorners ? SKColors.Red : new SKColor( 10, 20, 30 ), pixels.GetPixel( 10, 10 ) );
        painter.Render( pixels, ComposerTests.Frame( [], board: new( 20, 180, 80 ) ), viewport );
        Assert.Equal( new SKColor( 20, 180, 80 ), pixels.GetPixel( 200, 150 ) );
        Assert.Equal( new CacheUsage( 0, 0 ), painter.ImageUsage );
        painter.Render( pixels, ComposerTests.Frame( [], backdrop: Backdrop.Live ), viewport );
        Assert.Equal( SKColors.Red, pixels.GetPixel( 200, 150 ) );
    }

    [Fact]
    public void RemovingTextNodesRetiresGlyphBlobsAndSmallBudgetsRetireOversizeRuns( )
    {
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 80, 80 ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Text = "office café",
            TextStyle = new( "Sans", 24 )
        };

        foreach ( var budget in new[] { 128L, 8192L } )
        {
            using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), budget );
            using var painter = new FrameComposer( text );
            using var pixels = ComposerTests.Target( );
            var viewport = new Viewport( new( 400, 300 ) );
            painter.Render( pixels, ComposerTests.Frame( [shape] ), viewport );
            Assert.InRange( text.Usage.Bytes, 0, budget );
            Assert.Equal( budget == 128 ? 0 : 1, text.Usage.Entries );
            painter.Render( pixels, ComposerTests.Frame( [] ), viewport );
            Assert.Equal( new CacheUsage( 0, 0 ), text.Usage );
        }
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void VisualRedactionFiltersLowerPixelsInsteadOfPaintingAnOpaquePlaceholder( RedactionMode mode )
    {
        var asset = new AssetId( new string( 'c', 64 ) );
        var bytes = ScenePngBuilder.Image( 200, 200, PngColor.Rgba, ( x, _ ) => x / 16 % 2 == 0 ? SKColors.Black : SKColors.White );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 50, 50 ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Asset = asset,
            Size = new( 200, 200 )
        };

        var redact = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 80, 80 ), 0 ),
            Style = image.Style,
            Area = new( RedactionAreaKind.Rectangle, new( 100, 100 ) ),
            Mode = mode,
            Strength = 8
        };

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text, _ => bytes );
        using var pixels = ComposerTests.Target( );
        painter.Render( pixels, ComposerTests.Frame( [image, redact] ), new( new( 400, 300 ) ) );
        Assert.Equal( SKColors.Black, pixels.GetPixel( 55, 60 ) );

        // Composition correctness is checked elsewhere; final filter grids and appearance are Phase 9 contracts.
        var changedPixels = 0;
        for ( var y = 50; y < 150; y++ )
        {
            for ( var x = 50; x < 150; x++ )
            {
                if ( pixels.GetPixel( x, y ) != (x / 16 % 2 == 0 ? SKColors.Black : SKColors.White) )
                {
                    changedPixels++;
                }
            }
        }

        Assert.True( changedPixels > 0, "A visual filter must actually read and alter the lower layer." );
    }

    [Fact]
    public void EyedropperHintLeavesThePixelsBeingPickedVisible( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var hint = new DisplayNode( new( NodeLayer.Overlay, "eyedropper", 0 ), HintStrip.In( new( 0, 0, 400, 300 ) ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Eyedropper, "Click to sample" ) );

        painter.Render( pixels, ComposerTests.Frame( [ComposerTests.Box( 80, 80 )], hint ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 200, 20, 80 ), pixels.GetPixel( 100, 100 ) );
    }

    [Fact]
    public void SliderKnobPaintUsesRawPointerFractionRatherThanRoundedValue( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var widget = new DisplayNode( new( NodeLayer.Chrome, "slider", 0 ), new( 30, 30, 266, 70 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Slider, "Width", Value: 1, Slider: new( 1, 50, 0.75f, 1, [], SharpMarker.Interaction.Widgets.SliderCurve.Width ) ) );

        painter.Render( pixels, ComposerTests.Frame( [], widget ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 32, 114, 213 ), pixels.GetPixel( 203, 57 ) );
        Assert.Equal( new SKColor( 52, 53, 56 ), pixels.GetPixel( 80, 57 ) );
    }

    [Fact]
    public void DamageToAnotherControlKeepsAnUnchangedLabelsGlyphRunCached( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var first = new DisplayNode( new( NodeLayer.Chrome, "unchanged", 0 ), new( 20, 20, 160, 60 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, "Keep this label" ) );

        var second = first with { Key = new( NodeLayer.Chrome, "changing", 0 ), Bounds = new( 240, 100, 390, 140 ) };
        var viewport = new Viewport( new( 400, 300 ) );
        painter.Render( pixels, ComposerTests
            .Frame( [], first )
            .Add( second ), viewport );

        var cached = text.Layout( "Keep this label", new( "Sans", 13 ), null );
        painter.Render( pixels, ComposerTests
            .Frame( [], first )
            .Add( second with { Payload = new WidgetVisual( WidgetKind.Button, "Changed" ) } ), viewport );

        Assert.Same( cached, text.Layout( "Keep this label", new( "Sans", 13 ), null ) );
        painter.Render( pixels, ComposerTests.Frame( [] ), viewport );
        Assert.Equal( new CacheUsage( 0, 0 ), text.Usage );
    }

    [Fact]
    public void ReorderedChromeRepaintsOverlapsWithoutRepaintingDocument( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var first = new DisplayNode( new( NodeLayer.Chrome, "one", 0 ), new( 30, 30, 100, 100 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "" ) { Color = new( 255, 0, 0 ) } );

        var second = first with { Key = new( NodeLayer.Chrome, "two", 0 ), Payload = new WidgetVisual( WidgetKind.Swatch, "" ) { Color = new( 0, 0, 255 ) } };
        var viewport = new Viewport( new( 400, 300 ) );
        var frame = ComposerTests
            .Frame( [] )
            .Add( first )
            .Add( second );

        painter.Render( pixels, frame, viewport );
        Assert.Equal( SKColors.Blue, pixels.GetPixel( 60, 60 ) );
        var result = painter.Render( pixels, ComposerTests
            .Frame( [] )
            .Add( second )
            .Add( first ), viewport );

        Assert.False( result.DocumentRepainted );
        Assert.Equal( SKColors.Red, pixels.GetPixel( 60, 60 ) );
    }
}
