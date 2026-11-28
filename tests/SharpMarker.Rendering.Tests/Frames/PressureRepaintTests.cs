using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Committed pressure ink that the composer repaints because something beneath it moved looks exactly as a fresh full frame shows it.</summary>
public sealed class PressureRepaintTests
{
    private const int Frames = 4;

    private const int InkPoints = 120;

    internal static readonly Viewport View = new( new( 400, 300 ) );

    private static readonly AssetId Ground = new( new string( 'e', 64 ) );

    private static readonly ShapeId UnderneathId = ShapeId.New( );

    public static TheoryData<float, StrokeHalo, float> Cases( )
    {
        var cases = new TheoryData<float, StrokeHalo, float>( );
        foreach ( var scale in new[] { 1f, 5f / 3f, 2f } )
        {
            foreach ( var halo in new[] { StrokeHalo.Off, StrokeHalo.On, StrokeHalo.Auto } )
            {
                cases.Add( scale, halo, 1 );
                cases.Add( scale, halo, .5f );
            }
        }

        return cases;
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void DamagedFramesOverCommittedPressureInkEqualAFullRepaint( float scale, StrokeHalo halo, float opacity )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = Composer( text, halo );
        using var target = Target( scale );
        var ink = Ink( opacity );
        var partial = 0;
        for ( var frame = 0; frame < Frames; frame++ )
        {
            var nodes = Frame( [Underneath( frame ), ink] );
            var result = composer.Render( target, nodes, View, scale );
            partial += IsPartial( result, target ) ? 1 : 0;
            AssertFullRepaint( text, target, nodes, scale, halo );
        }

        Assert.True( partial > 0, "A highlighter moving beneath the ink must repaint only damaged regions." );
    }

    internal static FrameComposer Composer( SkiaTextLayoutEngine text, StrokeHalo halo, RenderBudgets? budgets = null )
    {
        var ground = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, y ) => y % 32 < 16 ? SKColors.Black : SKColors.White );

        return new FrameComposer( text, _ => ground, budgets, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
    }

    internal static SKBitmap Target( float scale ) =>
        new( ( int ) MathF.Round( View.Size.Width * scale ), ( int ) MathF.Round( View.Size.Height * scale ), SKColorType.Bgra8888, SKAlphaType.Premul );

    /// <summary>Black pressure ink along a wave, over black and white stripes, so auto finds stretches that need a halo.</summary>
    internal static StrokeShape Ink( float opacity, float shift = 0 )
    {
        var prototype = PressurePaintingTests.Stroke( );
        var points = ImmutableArray.CreateBuilder<Point2>( InkPoints );
        var pressure = ImmutableArray.CreateBuilder<float>( InkPoints );
        for ( var index = 0; index < InkPoints; index++ )
        {
            points.Add( new( 80 + shift + index * 2, 150 + 30 * MathF.Sin( index / 9f ) ) );
            pressure.Add( .25f + .75f * (1 + MathF.Sin( index / 7f )) / 2 );
        }

        return prototype with
        {
            Points = points.MoveToImmutable( ),
            Pressure = pressure.MoveToImmutable( ),
            Style = prototype.Style with { Width = 14, Opacity = opacity }
        };
    }

    /// <summary>A highlighter beneath the ink that moves by a pixel each frame, so the composer repaints the ink while it stays the same.</summary>
    internal static StrokeShape Underneath( int frame ) => new( )
    {
        Id = UnderneathId,
        Placement = new( new( 100 + frame % 2, 90 ), 0 ),
        Points = [new( 0, 0 ), new( 200, 120 )],
        Kind = StrokeKind.Highlighter,
        Style = PressurePaintingTests.Stroke( ).Style with { Width = 10, Stroke = new( 255, 0, 0 ) }
    };

    internal static ImmutableArray<DisplayNode> Frame( ImmutableArray<Shape> shapes ) =>
        ComposerTests.Frame( shapes, background: new ImageBackground( Ground ) { Frame = new( 0, 0, 400, 300 ) } );

    private static bool IsPartial( FrameResult result, SKBitmap target ) =>
        result.DeviceDamage is { } damage && damage.Width * damage.Height < target.Width * target.Height;

    private static void AssertFullRepaint( SkiaTextLayoutEngine text, SKBitmap target, ImmutableArray<DisplayNode> nodes, float scale, StrokeHalo halo )
    {
        using var fresh = Composer( text, halo );
        using var full = new SKBitmap( target.Info );
        fresh.Render( full, nodes, View, scale );

        Assert.True( full
            .Bytes.AsSpan( )
            .SequenceEqual( target.Bytes ), "A damaged frame over committed pressure ink must equal a full repaint." );
    }
}
