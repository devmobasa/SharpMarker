using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ReviewPainterTests
{
    [Theory]
    [InlineData( '\u2028' )]
    [InlineData( '\u2029' )]
    [InlineData( '\r' )]
    public void RequiredUnicodeBreaksAlwaysStartANewLine( char separator )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var layout = text.Layout( "one" + separator + "two", new( "Sans", 20 ), null );
        Assert.Equal( 2, layout.Lines.Length );
        Assert.Equal( 4, layout.Lines[1].Offset );
    }

    [Fact]
    public void AWordFitsWhenOnlyItsTrailingSpaceExceedsTheWrapWidth( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var style = new TextStyle( "Sans", 20 );
        var width = text.Layout( "first", style, null )
                        .Size.Width +
                    0.1f;

        var layout = text.Layout( "first second", style, width );
        Assert.Equal( "first ", layout.Lines[0].Text );
        Assert.True( layout
                         .Lines[0]
                         .Carets[^1].X <=
                     width );
    }

    [Fact]
    public void SquareDiagonalCapsAndItalicGlyphsStayInsidePaintedBounds( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var line = new LineShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Start = default,
            End = new( 90, 90 ),
            Style = ComposerTests.Box( 0, 0 )
                    .Style with
            {
                Width = 100,
                Cap = LineCap.Square,
                Join = LineJoin.Round,
                Fill = null
            }
        };

        Assert.True( painter.PaintedBounds( line )
                         .Left <=
                     100 - 70.7f );

        var label = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 50, 50 ), 0 ),
            Style = line.Style with { Width = 2 },
            Text = "f",
            TextStyle = new( "Sans", 140, Italic: true )
        };

        var bounds = painter.PaintedBounds( label );
        using var bitmap = ComposerTests.Target( );
        using var canvas = new SKCanvas( bitmap );
        canvas.Clear( SKColors.Transparent );
        painter.Paint( canvas, label );
        var painted = 0;
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            for ( var x = 0; x < bitmap.Width; x++ )
            {
                if ( bitmap.GetPixel( x, y )
                         .Alpha >
                     0 )
                {
                    painted++;
                    Assert.True( bounds.Contains( new( x + 0.5f, y + 0.5f ) ), "Italic ink must stay inside the damage bounds." );
                }
            }
        }

        Assert.True( painted > 100 );
    }

    [Fact]
    public void StyledFallbackGlyphsUseTheMatchedFaceWithoutApplyingSyntheticStyleTwice( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var style = new TextStyle( "Sans", 40, 700, Italic: true );
        using var fontStyle = new SKFontStyle( 700, 5, SKFontStyleSlant.Italic );
        using var face = SKFontManager.Default.MatchCharacter( "Sans", fontStyle, null, 0x1F600 );
        Assert.NotNull( face );
        using var font = new SKFont( face, 40 )
        {
            Hinting = SKFontHinting.None,
            Edging = SKFontEdging.Antialias,
            Subpixel = true,
            LinearMetrics = true
        };

        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 50, 50 ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Text = "😀",
            TextStyle = style
        };

        using var actual = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        using var a = new SKCanvas( actual );
        using var e = new SKCanvas( expected );
        a.Clear( SKColors.Transparent );
        e.Clear( SKColors.Transparent );
        painter.Paint( a, shape );
        using var paint = new SKPaint { Color = new( 200, 20, 80 ), IsAntialias = true };
        var baseline = text
            .Layout( "😀", style, null )
            .Lines[0].Baseline;

        e.DrawText( "😀", 50, 50 + baseline, SKTextAlign.Left, font, paint );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }

    [Fact]
    public void AShortLabelUsesGlyphInkBoundsInsteadOfTheWholeTypefaceBounds( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var label = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Text = "1",
            TextStyle = new( "Sans", 8 )
        };

        var bounds = painter.PaintedBounds( label );
        Assert.InRange( bounds.Width, 2, 10 );
        Assert.InRange( bounds.Height, 5, 14 );
    }

    [Fact]
    public void MissingImagesUseANeutralCrossedBox( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 50, 50 ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Asset = new( new string( 'a', 64 ) ),
            Size = new( 100, 100 )
        };

        composer.Render( target, ComposerTests.Frame( [image] ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 150, 150, 150 ), target.GetPixel( 75, 100 ) );
    }

    [Fact]
    public void ImagePixelCentersCopyExactlyAndFractionalEdgesHaveCoverage( )
    {
        var asset = new AssetId( new string( 'b', 64 ) );
        var bytes = ScenePngBuilder.Image( 20, 20, PngColor.Rgba, ( x, y ) => new SKColor( ( byte ) (x * 10), ( byte ) (y * 10), 17 ) );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => bytes );
        using var target = ComposerTests.Target( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 50.25f, 50.25f ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Asset = asset,
            Size = new( 20, 20 )
        };

        var exact = image with { Placement = new( new( 50, 50 ), 0 ) };
        composer.Render( target, ComposerTests.Frame( [exact], background: new TransparentBackground( ) ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 50, 50, 17 ), target.GetPixel( 55, 55 ) );
        composer.Render( target, ComposerTests.Frame( [image], background: new TransparentBackground( ) ), new( new( 400, 300 ) ) );
        Assert.InRange( target.GetPixel( 50, 55 )
            .Alpha, ( byte ) 1, ( byte ) 254 );

        Assert.InRange( target.GetPixel( 70, 55 )
            .Alpha, ( byte ) 1, ( byte ) 254 );

        Assert.Equal( 0, target.GetPixel( 71, 55 )
            .Alpha );
    }

    [Fact]
    public void ShortStandardArrowHeadsCannotReachPastThirtyPercentOfItsLength( )
    {
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Start = default,
            End = new( 20, 0 ),
            HeadLength = 32,
            HeadAngle = 30
        };

        var vertices = ArrowKind.Vertices( arrow );

        // The head reaches back at most 30% of the 20 px chord. Its base keeps 0.6 × the 6 px width per side, so the shaft cannot hide it.
        Assert.InRange( arrow.End.X - vertices[2].X, 0, 6.001f );
        Assert.InRange( MathF.Abs( vertices[2].Y ), 3.599f, 3.601f );
    }

    [Fact]
    public void AContinuousPanelFillsTheJointBetweenTwoCells( )
    {
        var s = Scenario.Start( );
        var frame = s.App.Build( );
        var a = frame.Single( node => node.Key.Owner == "toolbar:tool.select" );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new FrameComposer( text );
        using var target = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        painter.Render( target, frame, s.App.State.Viewport );
        Assert.Equal( new SKColor( 24, 25, 28 ), target.GetPixel( ( int ) a.Bounds.Right, ( int ) a.Bounds.Top + 2 ) );
    }

    [Fact]
    public void AMinimumSliderKnobFitsInsideItsCell( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var widget = new DisplayNode( new( NodeLayer.Chrome, "slider", 0 ), new( 30, 30, 266, 72 ), NodeSpace.Screen,
            new WidgetVisual( "Slider", "Width", Value: 1, Slider: new( 1, 50, 0, 1, [], SliderCurve.Width ) ) );

        composer.Render( target, ComposerTests.Frame( [], widget ), new( new( 400, 300 ) ) );
        Assert.Equal( new SKColor( 32, 114, 213 ), target.GetPixel( 38, 58 ) );
        Assert.NotEqual( new SKColor( 32, 114, 213 ), target.GetPixel( 30, 58 ) );
    }

    [Fact]
    public void CalloutNumberIgnoresUnsupportedRotation( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var a = ComposerTests.Target( );
        using var b = ComposerTests.Target( );
        var shape = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 180, 140 ), 0 ),
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Radius = 30,
            Number = 12
        };

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( a, ComposerTests.Frame( [shape] ), viewport );
        composer.Render( b, ComposerTests.Frame( [shape with { Placement = shape.Placement with { Rotation = 0.7f } }] ), viewport );
        Assert.Equal( a.Bytes, b.Bytes );
    }

    [Fact]
    public void RepaintingCachedIconsAndLabelsHasABoundedSmallAllocation( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var frame = ComposerTests.Frame( [] );
        string[] keys = [CommandIds.ToolPen, "tool.arrow", "tool.callout", "tool.highlighter", "tool.select", "history.undo", "picker.copy", "picker.paste"];
        for ( var i = 0; i < keys.Length; i++ )
        {
            frame = frame.Add( new( new( NodeLayer.Chrome, "icon", i ), new( 20 + i * 40, 20, 58 + i * 40, 58 ), NodeSpace.Screen,
                new WidgetVisual( "Button", "Icon" ) { IconKey = keys[i] } ) );
        }

        var alternate = frame
            .Select( node => node.Key.Layer == NodeLayer.Chrome ? node with { Payload = (( WidgetVisual ) node.Payload) with { Hovered = true } } : node )
            .ToImmutableArray( );

        for ( var i = 0; i < 10; i++ )
        {
            composer.Render( pixels, i % 2 == 0 ? frame : alternate, viewport );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var i = 0; i < 30; i++ )
            {
                composer.Render( pixels, i % 2 == 0 ? frame : alternate, viewport );
            }
        } );

        Assert.InRange( bytes, 0, 100_000 );
    }
}
