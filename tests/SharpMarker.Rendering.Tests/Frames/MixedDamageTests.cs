using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class MixedDamageTests
{
    [Theory]
    [InlineData( 400, 300, 1, SKColorType.Rgba8888, false )]
    [InlineData( 400, 300, 1, SKColorType.Rgba8888, true )]
    [InlineData( 800, 600, 2, SKColorType.Bgra8888, false )]
    [InlineData( 800, 600, 2, SKColorType.Bgra8888, true )]
    [InlineData( 4608, 2592, 2, SKColorType.Bgra8888, false )]
    [InlineData( 4608, 2592, 2, SKColorType.Bgra8888, true )]
    public void MixedEditsAndPreviewsMatchFullPaintingOnRotatingTargets( int width, int height, int scale, SKColorType color, bool filters )
    {
        // Every operation is exercised, with generated ordering to expose stale pixels and dependency chains.
        Gen
            .Int[0, 17]
            .Array[8, 16]
            .Sample( random => Exercise( random, width, height, scale, color, filters ), iter: width > 1000 ? 2 : 12 );
    }

    [Theory]
    [InlineData( 400, 300, 1, SKColorType.Rgba8888 )]
    [InlineData( 800, 600, 2, SKColorType.Bgra8888 )]
    [InlineData( 4608, 2592, 2, SKColorType.Bgra8888 )]
    public void ConsecutiveLongTranslucentInkFramesMatchFullPaintingWithChangingStatus( int width, int height, int scale, SKColorType color ) =>
        Exercise( [11, 11, 1, 6, 8, 15, 15, 15, 15, 4, 15], width, height, scale, color, true );

    [Theory]
    [InlineData( 400, 300, 1, SKColorType.Rgba8888 )]
    [InlineData( 800, 600, 2, SKColorType.Bgra8888 )]
    public void ThickArrowEditsAndPreviewsMatchFullPainting( int width, int height, int scale, SKColorType color )
    {
        // Heads that grow with the stroke must stay inside the damage their bounds report, through every edit and preview.
        Gen
            .Int[0, 17]
            .Array[8, 16]
            .Sample( random => Exercise( random, width, height, scale, color, false,
                ThickArrows( ) ), iter: 6 );
    }

    private static void Exercise( int[] random, int width, int height, int scale, SKColorType color, bool filters, ImmutableArray<Shape>? source = null )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var bytes = ScenePngBuilder.Image( 32, 32, PngColor.Rgba, ( x, y ) => new( ( byte ) (x * 8), ( byte ) (y * 8), 90 ) );
        using var partial = new FrameComposer( text, _ => bytes );
        using var full = new FrameComposer( referenceText, _ => bytes );
        using var expected = new SKBitmap( width, height, color, SKAlphaType.Premul );
        var targets = Enumerable
            .Range( 0, 3 )
            .Select( _ => new SKBitmap( expected.Info ) )
            .ToArray( );

        try
        {
            var shapes = source ?? MixedShapes( );
            if ( !filters )
            {
                shapes = shapes
                    .Where( shape => shape is not RedactionShape )
                    .ToImmutableArray( );
            }

            var initialCount = shapes.Length;
            var viewport = new Viewport( new( ( float ) width / scale, ( float ) height / scale ) );
            var backdrop = new Backdrop( new( 245, 240, 230 ), null );
            var frameIndex = 0;
            foreach ( var operation in Enumerable
                         .Range( 0, 18 )
                         .Concat( random ) )
            {
                ShapePreviewVisual? preview = null;
                var first = shapes[0];
                var targetIds = new HashSet<ShapeId> { first.Id };
                switch ( operation )
                {
                    case 0:
                        shapes = shapes.SetItem( 0, first with { Placement = first.Placement with { Origin = new( 90, 105 ) } } );

                        break;
                    case 1:
                        shapes = shapes.SetItem( 0, first with { Style = first.Style with { Opacity = 0.4f } } );

                        break;
                    case 2:
                        shapes = shapes.Insert( 2, ComposerTests.Box( 180, 90 ) );

                        break;
                    case 3:
                        if ( shapes.Length > initialCount )
                        {
                            shapes = shapes.RemoveAt( 2 );
                        }

                        break;
                    case 4:
                        shapes = shapes.SetItem( 0, first with { Placement = first.Placement with { Rotation = 0.8f } } );

                        break;
                    case 5:
                        viewport = viewport.ZoomAt( viewport.Zoom == 1 ? 1.3f : 1, new( 180, 140 ) );

                        break;
                    case 6:
                        viewport = viewport with { Pan = new( frameIndex % 2 * 10, 12 ) };

                        break;
                    case 7:
                        backdrop = Backdrop.Of( BoardLook.Transparent,
                            new ImageBackground( new( new string( 'a', 64 ) ), ImageFit.Stretch ) { Frame = new( 0, 0, 400, 300 ) } );

                        break;
                    case 8:
                        backdrop = new( new( 220, 240, 245 ), null );

                        break;
                    case 9:
                        preview = new MoveVisual( targetIds, new( 25, -15 ), null );

                        break;
                    case 10:
                        preview = new StyleVisual( targetIds, new( "width" ), new PropertyValue.Number( 15 ) );

                        break;
                    case 11:
                        preview = new ReplaceVisual( first with { Placement = new( new( 230, 160 ), -0.3f ) } );

                        break;
                    case 12:
                        preview = new EraseVisual( ImmutableStack<ShapeId>.Empty.Push( first.Id ) );

                        break;
                    case 17:
                        var rotationKinds = KindCatalog.Create( );
                        preview = new RotateVisual( targetIds, new Dictionary<ShapeId, Rect2>
                        {
                            [first.Id] = rotationKinds
                                .For( first )
                                .LocalBounds( first, new( text, _ => null ) )
                        }, targetIds, new( 160, 140 ), 0.7f );

                        break;
                    case 16:
                        var kinds = KindCatalog.Create( );
                        var local = kinds
                            .For( first )
                            .LocalBounds( first, new( text, _ => null ) );

                        var anchors = new Dictionary<ShapeId, ResizeShapeAnchor>
                        {
                            [first.Id] = new( local, first.Placement.Transform( local ), first.Placement.Origin, null, ResizeAnchor.TopLeft,
                                new( local.Left, local.Top ) )
                        };

                        preview = new ResizeVisual( targetIds, ResizeMode.SingleShape, ResizeSpace.ShapeLocal, anchors, local,
                            new( local.Left, local.Top, local.Right + 30, local.Bottom + 20 ), 1.2f, 1.3f, new( "se" ), default, Modifiers.None );

                        break;
                    case 13:
                        shapes = shapes
                            .Reverse( )
                            .ToImmutableArray( );

                        break;
                }

                var chrome = new DisplayNode( new( NodeLayer.Chrome, TestNodeNames.Status, 0 ),
                    new( 0, viewport.Size.Height - 28, viewport.Size.Width, viewport.Size.Height ), NodeSpace.Screen,
                    new StatusVisual( $"Zoom {viewport.Zoom:F2} · Frame {frameIndex}", null ) );

                var frame = ComposerTests.Frame( shapes, chrome, preview: preview, backdrop: backdrop );
                if ( operation is 14 or 15 )
                {
                    frame = frame.Add( Ink( operation, frameIndex ) );
                }

                var actual = targets[frameIndex++ % targets.Length];
                partial.Render( actual, frame, viewport, scale );
                full.Render( expected, frame, viewport, scale, forceFull: true );
                var actualBytes = actual.Bytes;
                var expectedBytes = expected.Bytes;
                if ( !actualBytes
                        .AsSpan( )
                        .SequenceEqual( expectedBytes ) )
                {
                    using var a = SKImage.FromBitmap( actual );
                    using var e = SKImage.FromBitmap( expected );
                    File.WriteAllBytes( Path.Combine( AppContext.BaseDirectory, "mixed-actual.png" ), a
                        .Encode( )
                        .ToArray( ) );

                    File.WriteAllBytes( Path.Combine( AppContext.BaseDirectory, "mixed-expected.png" ), e
                        .Encode( )
                        .ToArray( ) );

                    var max = Enumerable
                        .Range( 0, actualBytes.Length )
                        .Max( i => Math.Abs( actualBytes[i] - expectedBytes[i] ) );

                    var pixel = Enumerable
                                    .Range( 0, actualBytes.Length )
                                    .First( i => actualBytes[i] != expectedBytes[i] ) /
                                4;

                    var x = pixel % width;
                    var y = pixel / width;
                    Assert.Fail( $"First difference: {x},{y}: {actual.GetPixel( x, y )} vs {expected.GetPixel( x, y )}; op {operation}, max {max}." );
                }

                Assert.True( actualBytes
                        .AsSpan( )
                        .SequenceEqual( expectedBytes ),
                    $"Partial/full mismatch at {width}x{height}, scale {scale}, operation {operation}, frame {frameIndex}." );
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

    internal static ImmutableArray<Shape> MixedShapes( )
    {
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Pen );

        return
        [
            new PolygonShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 170, 40 ), 0.6f ),
                Style = style with { Fill = new Rgba( 140, 80, 120 ) },
                Generator = new( PolygonGeneratorKind.Regular, 7 ),
                Vertices = PolygonGeneratorGeometry.Regular( new( 0, 0, 80, 80 ), 7 )
            },
            ComposerTests.Box( 70, 85 ) with { Placement = new( new( 70, 85 ), 0.3f ) },
            new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100, 160 ), -0.2f ),
                Style = style,
                Text = "italic office café wrap",
                TextStyle = new( "Sans", 26, Italic: true, Halo: true, Background: new Rgba( 230, 220, 170 ) ),
                WrapWidth = 130
            },
            new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 220, 30 ), 0.4f ),
                Style = style,
                Size = new( 80, 70 ),
                Asset = new( new string( 'a', 64 ) )
            },
            new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 160, 130 ), 0.2f ),
                Style = style with { Width = 20, Cap = LineCap.Square },
                Points = [new( 0, 0 ), new( 50, 40 ), new( 100, 0 )]
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 200 ), -0.4f ),
                Style = style,
                End = new( 100, -40 ),
                Heads = ArrowHeads.Both
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 85, 210 ), -0.2f ),
                Style = style with { Width = 4, Opacity = 0.5f },
                End = new( 150, 10 ),
                ArrowStyle = ArrowStyle.Curved,
                Heads = ArrowHeads.Both,
                Bend = 0.5f,
                Label = 2
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 225 ), 0.1f ),
                Style = style with { Width = 4, Opacity = 0.5f },
                End = new( 125, -10 ),
                ArrowStyle = ArrowStyle.Pointy,
                Heads = ArrowHeads.Start
            },
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 75, 95 ), 0.2f ),
                Style = style,
                Area = new( RedactionAreaKind.Rectangle, new( 70, 55 ) ),
                Mode = RedactionMode.Blur,
                Strength = 3
            },
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 140 ), -0.25f ),
                Style = style,
                Area = new( RedactionAreaKind.Ellipse, new( 70, 55 ) ),
                Mode = RedactionMode.Pixelate,
                Strength = 5
            },
            ComposerTests.Box( 280, 240 ),
            .. Enumerable
                .Range( 0, 8 )
                .Select( index => ( Shape ) (ComposerTests.Box( 280 + index * 40, 240 ) with
                {
                    Style = style with { Fill = new Rgba( 80, 140, 160 ), Opacity = 0.35f }, Size = new( 60, 55 )
                }) )
        ];
    }

    private static ImmutableArray<Shape> ThickArrows( )
    {
        var style = Session
            .Create( )
            .Tools.StyleFor( Tool.Arrow );

        return
        [
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 60, 80 ), 0.3f ),
                Style = style with { Width = 19 },
                End = new( 160, -20 ),
                ArrowStyle = ArrowStyle.Pointy
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 120, 200 ), 0 ),
                Style = style with { Width = 40, Opacity = 0.6f },
                End = new( 60, -180 ),
                Heads = ArrowHeads.Both
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 250, 120 ), -0.2f ),
                Style = style with { Width = 30 },
                End = new( -130, -30 ),
                ArrowStyle = ArrowStyle.Curved,
                Heads = ArrowHeads.Start,
                Bend = 0.5f,
                Label = 4
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 40, 250 ), 0 ),
                Style = style with { Width = 12, Cap = LineCap.Square },
                End = new( 260, -30 )
            },
            ComposerTests.Box( 280, 240 ),
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 300, 60 ), 0.5f ),
                Style = style with { Width = 50, Opacity = 0.5f },
                End = new( -60, 40 ),
                ArrowStyle = ArrowStyle.Pointy,
                Heads = ArrowHeads.Both
            }
        ];
    }

    private static DisplayNode Ink( int operation, int frame )
    {
        var prototype = new StrokeShape
        {
            Id = new( Guid.Parse( "546d5bfb-1470-479a-b2c0-378681053e29" ) ),
            Placement = default,
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Pen ) with
            {
                Opacity = operation == 14 ? 1 : 0.35f
            },
            Points = []
        };

        var points = Enumerable
            .Range( 0, 10_000 + frame )
            .Select( i => new Point2( 20 + i * 0.024f, 60 + MathF.Sin( i * 0.02f ) * 15 ) )
            .ToImmutableArray( );

        return new( new( NodeLayer.Live, "ink", 0 ), new( 15, 40, 310, 85 ), NodeSpace.World, new InkVisual( prototype, null, points ) );
    }
}
