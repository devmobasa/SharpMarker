using System.Diagnostics;
using CsCheck;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The halo of a translucent shape is cut out in a layer of its own. The layer must hold all of the halo, caps and mitres too, and must not be as
/// large as the output, which would cost a pass over the whole output for every shape.
/// </summary>
[Collection( "Rendering frame budgets" )]
public sealed class HaloLayerTests
{
    private const int GeneratedShapes = 400;

    /// <summary>
    /// How opaque a pixel of the opaque shape must be before the translucent one has to show there too. At a sharp tip, where the halo and the
    /// ink both cover little of a pixel, the opaque shape can show faintly where the other shows nothing.
    /// </summary>
    private const int VisibleAlpha = 96;

    private const int BudgetShapes = 50;

    private const int Columns = 10;

    private const int Spacing = 120;

    private const int WarmupPaints = 3;

    private const int MeasuredPaints = 9;

    /// <summary>
    /// How many times as long a page may take with halos as without. It measured 10 times with layers as large as their shapes, 20 to 23 times
    /// for pressure ink, whose layers start at the output's origin, and 330 to 1,700 times with layers as large as the output. Both pages are
    /// timed in the same round, so a busy machine slows both.
    /// </summary>
    private const double MostTimes = 60;

    /// <summary>A shape of one kind with a style and a place of its own.</summary>
    private readonly record struct Sample( int Kind, float Width, LineCap Cap, LineJoin Join, float Rotation, float Zoom );

    [Fact]
    public void ATranslucentShapeShowsItsHaloAsFarAsAnOpaqueOne( ) => Gen
        .Select( Gen.Int[0, 6], Gen.Float[1, 24], Gen.Enum<LineCap>( ), Gen.Enum<LineJoin>( ), Gen.Float[0, 6], Gen.Float[0.5f, 2],
            ( kind, width, cap, join, rotation, zoom ) => new Sample( kind, width, cap, join, rotation, zoom ) )
        .Sample( AssertHaloIsWhole, iter: GeneratedShapes );

    private static void AssertHaloIsWhole( Sample sample )
    {
        var shape = Shaped( sample );
        using var opaque = Paint( shape, sample.Zoom );
        using var translucent = Paint( shape with { Style = shape.Style with { Opacity = 0.5f } }, sample.Zoom );

        var cut = 0;
        for ( var y = 0; y < opaque.Height; y++ )
        {
            for ( var x = 0; x < opaque.Width; x++ )
            {
                if ( opaque.GetPixel( x, y ).Alpha >= VisibleAlpha && translucent.GetPixel( x, y ).Alpha == 0 )
                {
                    cut++;
                }
            }
        }

        Assert.Equal( 0, cut );
    }

    private static SKBitmap Paint( Shape shape, float zoom )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text ) { Colors = InkColors.For( ColorProfile.Normal, StrokeHalo.On ) };
        var target = new SKBitmap( 300, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( target );
        canvas.Clear( SKColors.Transparent );
        canvas.Translate( target.Width / 2f, target.Height / 2f );
        canvas.Scale( zoom );
        painter.Paint( canvas, shape );

        return target;
    }

    private static Shape Shaped( Sample sample )
    {
        var style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ) with
        {
            Width = sample.Width,
            Cap = sample.Cap,
            Join = sample.Join
        };

        var id = ShapeId.New( );
        var placement = new Placement( new( -20, -15 ), sample.Rotation );
        var filled = style with { Fill = new Rgba( 80, 140, 160 ) };

        return sample.Kind switch
        {
            0 => new StrokeShape { Id = id, Placement = placement, Style = style, Points = [new( 0, 0 ), new( 40, 6 ), new( 0, 12 ), new( 40, 30 )] },
            1 => new StrokeShape { Id = id, Placement = placement, Style = style, Points = [new( 10, 10 )] },
            2 => new LineShape { Id = id, Placement = placement, Style = style, End = new( 40, 25 ) },
            3 => new ArrowShape { Id = id, Placement = placement, Style = style, End = new( 45, 30 ), Heads = ArrowHeads.Both },
            4 => new RectangleShape { Id = id, Placement = placement, Style = filled, Size = new( 40, 30 ) },
            5 => new PolygonShape
            {
                Id = id,
                Placement = placement,
                Style = filled,
                Generator = new( PolygonGeneratorKind.Regular, 3 ),
                Vertices = PolygonGeneratorGeometry.Regular( new( 0, 0, 40, 30 ), 3 )
            },
            _ => new StrokeShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                Points = [new( 0, 0 ), new( 40, 6 ), new( 0, 30 )],
                Pressure = [0.4f, 1, 0.6f]
            }
        };
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Performance" )]
    public void HalosOfSmallTranslucentShapesCostNoOutputSizedLayers( bool pressure ) => FrameBudget.AssertFits( ( ) => Measure( pressure ) );

    private static FrameBudgetRound Measure( bool pressure )
    {
        using var output = SKSurface.Create( new SKImageInfo( 3840, 2160, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        var document = PressureRasterTests.Document( [.. Enumerable.Range( 0, BudgetShapes ).Select( index => Small( index, pressure ) )] );

        var bare = MedianPaint( output, document, StrokeHalo.Off );
        var rimmed = MedianPaint( output, document, StrokeHalo.On );

        return new( rimmed < bare * MostTimes, $"{BudgetShapes} halos: median={rimmed:F2} ms, without halos={bare:F2} ms, at most {MostTimes} times" );
    }

    private static double MedianPaint( SKSurface output, DocumentVisual document, StrokeHalo halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );

        // Without kept images, pressure ink is filled directly, as on a canvas that is not the composer's.
        using var painter = new ShapePainter( text, budgets: new( PressureRasters: 0 ) ) { Colors = InkColors.For( ColorProfile.Normal, halo ) };
        var view = new Viewport( new( 1920, 1080 ) );
        var times = new List<double>( );
        for ( var index = 0; index < WarmupPaints + MeasuredPaints; index++ )
        {
            var started = Stopwatch.GetTimestamp( );
            painter.PaintDocument( output.Canvas, document, view, scale: 2 );
            output.Canvas.Flush( );
            if ( index >= WarmupPaints )
            {
                times.Add( Stopwatch.GetElapsedTime( started ).TotalMilliseconds );
            }
        }

        times.Sort( );

        return times[times.Count / 2];
    }

    private static Shape Small( int index, bool pressure )
    {
        var at = new Point2( 40 + index % Columns * Spacing, 40 + index / Columns * Spacing );
        if ( pressure )
        {
            var stroke = PressurePaintingTests.Stroke( );

            return stroke with
            {
                Id = ShapeId.New( ),
                Placement = new( at, 0 ),
                Points = [new( 0, 0 ), new( 30, 20 ), new( 60, 0 )],
                Pressure = [0.4f, 1, 0.6f],
                Style = stroke.Style with { Width = 8, Opacity = 0.5f }
            };
        }

        var box = ComposerTests.Box( at.X, at.Y );

        return box with { Style = box.Style with { Fill = new Rgba( 80, 140, 160, 120 ) } };
    }
}
