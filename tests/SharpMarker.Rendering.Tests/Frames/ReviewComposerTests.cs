using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ReviewComposerTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APreviewOnlyDamagesItsTargets( bool style )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var shape = ComposerTests.Box( 30, 80 );
        var shapes = ImmutableArray.Create<Shape>( shape, ComposerTests.Box( 300, 220 ) );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, ComposerTests.Frame( shapes ), viewport );
        ShapePreviewVisual preview = style
            ? new StyleVisual( new HashSet<ShapeId> { shape.Id }, new( "width" ), new PropertyValue.Number( 8 ) )
            : new MoveVisual( new HashSet<ShapeId> { shape.Id }, new( 3, 2 ), null );

        var result = composer.Render( pixels, ComposerTests.Frame( shapes, preview: preview ), viewport );
        Assert.NotNull( result.DeviceDamage );
        Assert.True( result.DeviceDamage.Value.Right < 200, "An unrelated shape must not be included in preview damage." );
    }

    [Fact]
    public void RotatingWarmTargetsAccumulatesOnlyMissedChanges( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var targets = Enumerable
            .Range( 0, 3 )
            .Select( _ => ComposerTests.Target( ) )
            .ToArray( );

        try
        {
            var shape = ComposerTests.Box( 60, 90 );
            var viewport = new Viewport( new( 400, 300 ) );
            foreach ( var target in targets )
            {
                composer.Render( target, ComposerTests.Frame( [shape] ), viewport );
            }

            for ( var i = 0; i < 6; i++ )
            {
                shape = shape with { Placement = new( new( 60 + i * 2, 90 ), 0 ) };
                var result = composer.Render( targets[i % 3], ComposerTests.Frame( [shape] ), viewport );
                Assert.True( result.DeviceDamage is null || result.DeviceDamage.Value.Width < 200, "Warm target changes must stay partial." );
            }

            using var reference = ComposerTests.Target( );
            composer.Render( reference, ComposerTests.Frame( [shape] ), viewport, forceFull: true );
            foreach ( var target in targets )
            {
                composer.Render( target, ComposerTests.Frame( [shape] ), viewport );
                Assert.Equal( reference.Bytes, target.Bytes );
            }
        }
        finally
        {
            foreach ( var target in targets )
            {
                target.Dispose( );
            }
        }
    }

    [Fact]
    public void UnrelatedEditDoesNotRepaintAVisualRedaction( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var changed = ComposerTests.Box( 270, 220 );
        var redact = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 20 ), 0 ),
            Style = changed.Style,
            Area = new( RedactionAreaKind.Rectangle, new( 50, 50 ) ),
            Mode = RedactionMode.Blur,
            Strength = 3
        };

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, ComposerTests.Frame( [redact, changed] ), viewport );
        changed = changed with { Placement = new( new( 280, 220 ), 0 ) };
        var result = composer.Render( pixels, ComposerTests.Frame( [redact, changed] ), viewport );
        Assert.True( result.DeviceDamage!.Value.Left > 200, "An unrelated edit must not invalidate a filter." );
    }

    [Theory]
    [InlineData( "move" )]
    [InlineData( "resize" )]
    [InlineData( "style" )]
    public void PreviewPaintingDoesNotAllocateBoundsForEveryStroke( string gesture )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen );

        var shapes = Enumerable
            .Range( 0, 10_000 )
            .Select( i => ( Shape ) new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 70 + i % 100 * 20, 80 + i / 100 * 20 ), 0 ),
                Style = style,
                Points = [new( 0, 0 ), new( 5, 3 ), new( 10, 0 )]
            } )
            .ToImmutableArray( );

        var first = shapes[0];
        var ids = new HashSet<ShapeId> { first.Id };
        var bounds = new Rect2( 0, 0, 10, 3 );
        var anchors = new Dictionary<ShapeId, ResizeShapeAnchor>
        {
            [first.Id] = new( bounds, first.Placement.Transform( bounds ), new( 75, 82 ), null, ResizeAnchor.TopLeft, default )
        };

        var basis = ComposerTests.Frame( shapes );
        var document = ( DocumentVisual ) basis[1].Payload;
        var frames = Enumerable
            .Range( 0, 2 )
            .Select( i => basis.SetItem( 1, basis[1] with
            {
                Payload = new DocumentVisual( document.Nodes, gesture switch
                {
                    "move" => new MoveVisual( ids, new( i * 5, 0 ), null ),
                    "style" => new StyleVisual( ids, new( "opacity" ), new PropertyValue.Number( i == 0 ? 1 : 0.5f ) ),
                    _ => new ResizeVisual( ids, ResizeMode.SingleShape, ResizeSpace.ShapeLocal, anchors, bounds, new( 0, 0, 10 + i * 5, 3 ),
                        1 + i * 0.5f, 1, new( "se" ), default, Modifiers.None )
                } )
            } ) )
            .ToArray( );

        var viewport = new Viewport( new( 400, 300 ) );
        for ( var i = 0; i < 10; i++ )
        {
            composer.Render( pixels, frames[i % 2], viewport );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var i = 0; i < 10; i++ )
            {
                Assert.True( composer.Render( pixels, frames[i % 2], viewport )
                    .DocumentRepainted );
            }
        } );

        Assert.InRange( bytes, 0, 150_000 );
    }

    /// <summary>
    /// A full repaint of a page of strokes, as at a zoom settle or a page shown, allocates nothing for each stroke: the box around a stroke's
    /// points, which painting asks for its turning centre, is worked out without an enumerator or a box for each point.
    /// </summary>
    [Fact]
    public void AFullRepaintOfStrokesAllocatesNothingPerStroke( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen );

        var strokes = Enumerable
            .Range( 0, RepaintedStrokes )
            .Select( i => ( Shape ) new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( i % 50 * 8, i / 50 * 7 ), 0 ),
                Style = style,
                Points = [new( 0, 0 ), new( 5, 3 ), new( 10, 0 ), new( 12, 6 )]
            } )
            .ToImmutableArray( );

        var frame = ComposerTests.Frame( strokes );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, frame, viewport );
        composer.Render( pixels, frame, viewport, forceFull: true );

        var bytes = AllocationMeasurement.Minimum( ( ) => composer.Render( pixels, frame, viewport, forceFull: true ) );

        Assert.True( bytes < RepaintedStrokes * FrameBytesPerStroke, $"A full repaint of {RepaintedStrokes} strokes allocated {bytes} bytes." );
    }

    /// <summary>
    /// Nor does it for callouts, numbered arrows and pressure strokes: their numbers and number styles are kept, and a pressure stroke's halo
    /// ink is made only for a halo that shows.
    /// </summary>
    [Fact]
    public void AFullRepaintOfBadgesAndPressureInkAllocatesNothingPerShape( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var tools = Session
            .Create( )
            .Tools;

        var shapes = Enumerable
            .Range( 0, RepaintedStrokes / 4 )
            .SelectMany( i => Badges( tools, i ) )
            .ToImmutableArray( );

        var frame = ComposerTests.Frame( shapes );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, frame, viewport );
        composer.Render( pixels, frame, viewport, forceFull: true );

        var bytes = AllocationMeasurement.Minimum( ( ) => composer.Render( pixels, frame, viewport, forceFull: true ) );

        Assert.True( bytes < shapes.Length * FrameBytesPerStroke, $"A full repaint of {shapes.Length} badges and strokes allocated {bytes} bytes." );
    }

    /// <summary>A callout, a numbered arrow and a pressure stroke, numbered from <paramref name="index"/>.</summary>
    private static IEnumerable<Shape> Badges( ToolSettings tools, int index )
    {
        var origin = new Point2( index % 25 * 16, index / 25 * 14 );
        yield return new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = tools.StyleFor( Tool.Callout ),
            Radius = 10,
            Number = index % 12 + 1
        };

        yield return new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = tools.StyleFor( Tool.Pen ),
            End = new( 14, 6 ),
            Label = index % 9 + 1
        };

        yield return new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = tools.StyleFor( Tool.Pen ),
            Points = [new( 0, 0 ), new( 5, 3 ), new( 10, 0 )],
            Pressure = [0.4f, 0.8f, 0.6f]
        };
    }

    private const int RepaintedStrokes = 2000;

    /// <summary>The frame's own damage lists and result, spread over its strokes: under four bytes a stroke, where each stroke's bounds cost 56.</summary>
    private const int FrameBytesPerStroke = 4;

    [Fact]
    public void ALocalEditInADenseSceneDoesNotPropagateAcrossTouchingNeighbors( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var shapes = Enumerable
            .Range( 0, 10_000 )
            .Select( i => ComposerTests.Box( i % 100 * 4, i / 100 * 4 ) with
            {
                Size = new( 1, 1 ),
                Style = ComposerTests.Box( 0, 0 )
                        .Style with
                {
                    Width = 1,
                    Opacity = 0.5f
                }
            } )
            .Cast<Shape>( )
            .ToImmutableArray( );

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, ComposerTests.Frame( shapes ), viewport );
        var changed = shapes.SetItem( 5050, shapes[5050] with { Style = shapes[5050].Style with { Opacity = 0.3f } } );
        var frame = ComposerTests.Frame( changed );
        var result = composer.Render( pixels, frame, viewport );
        Assert.True( result.Regions.Sum( box => box.Width * box.Height ) < 10_000, "A local edit must keep local damage." );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var full = new FrameComposer( referenceText );
        full.Render( expected, frame, viewport, forceFull: true );
        Assert.Equal( expected.Bytes, pixels.Bytes );
    }

    [Fact]
    public void ChromeFramesDoNotAllocateSceneSizedTextRetention( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var shape = ComposerTests.Box( 80, 80 );
        var frame = ComposerTests.Frame( [shape] );
        var widget = new DisplayNode( new( NodeLayer.Chrome, "button", 0 ), new( 10, 10, 42, 42 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, "Pen" ) );
        var frames = new[] { frame.Add( widget ), frame.Add( widget with { Bounds = widget.Bounds.Translate( new( 2, 0 ) ) } ) };
        for ( var i = 0; i < 10; i++ )
        {
            composer.Render( pixels, frames[i % 2], viewport );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var i = 0; i < 30; i++ )
            {
                composer.Render( pixels, frames[i % 2], viewport );
            }
        } );

        Assert.InRange( bytes, 0, 40_000 );
    }

    [Fact]
    public void AFilterInLiveLayerFailsWithAnExplicitContractInsteadOfStaleRaster( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, ComposerTests.Frame( [] ), viewport );
        var shape = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Area = new( RedactionAreaKind.Rectangle, new( 30, 30 ) ),
            Mode = RedactionMode.Blur,
            Strength = 3
        };

        var frame = ComposerTests
            .Frame( [] )
            .Add( new( new( NodeLayer.Live, "invalid-filter", 0 ), new( 0, 0, 30, 30 ), NodeSpace.World, shape ) );

        Assert.Throws<ArgumentException>( ( ) => composer.Render( pixels, frame, viewport ) );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( .4f )]
    public void ExtendingInkDamagesOnlyTheNewSegment( float opacity )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, budgets: new( Paths: 16 ) );
        using var pixels = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ComposerTests.Box( 0, 0 )
                    .Style with
            {
                Fill = null,
                Width = 4,
                Opacity = opacity
            },
            Points = [new( 20, 90 ), new( 200, 90 )]
        };

        var node = new DisplayNode( new( NodeLayer.Live, "ink", 0 ), new( 18, 88, 202, 92 ), NodeSpace.World, new InkVisual( stroke, null, stroke.Points ) );
        composer.Render( pixels, ComposerTests
            .Frame( [] )
            .Add( node ), viewport );

        Assert.Equal( 1, composer.PathUsage.Entries );
        var frame = ComposerTests
            .Frame( [] )
            .Add( node with { Bounds = new( 18, 88, 212, 92 ), Payload = new InkVisual( stroke, null, stroke.Points.Add( new( 210, 90 ) ) ) } );

        var result = composer.Render( pixels, frame, viewport );
        Assert.True( result.DeviceDamage!.Value.Left >= 190, "An append must not damage old ink." );
        using var expected = ComposerTests.Target( );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var reference = new FrameComposer( referenceText );
        reference.Render( expected, frame, viewport, forceFull: true );
        Assert.Equal( expected.Bytes, pixels.Bytes );
    }

    [Fact]
    public void AnOversizedActiveImageIsDecodedOnceUntilItRetires( )
    {
        var asset = new AssetId( new string( 'c', 64 ) );
        var bytes = SharpMarker.TestSupport.ScenePngBuilder.Image( 100, 100, SharpMarker.TestSupport.PngColor.Rgba, ( _, _ ) => SKColors.Green );
        var reads = 0;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ =>
        {
            reads++;

            return bytes;
        }, new( Images: 1024 ) );

        using var pixels = ComposerTests.Target( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ComposerTests.Box( 0, 0 )
                .Style,
            Asset = asset,
            Size = new( 100, 100 )
        };

        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( pixels, ComposerTests.Frame( [image] ), viewport );
        for ( var i = 0; i < 3; i++ )
        {
            image = image with { Placement = new( new( 2 + i, 2 ), 0 ) };
            composer.Render( pixels, ComposerTests.Frame( [image] ), viewport );
        }

        Assert.Equal( 1, reads );
        composer.Render( pixels, ComposerTests.Frame( [] ), viewport );
        Assert.Equal( 0, composer.ImageUsage.Entries );
    }
}
