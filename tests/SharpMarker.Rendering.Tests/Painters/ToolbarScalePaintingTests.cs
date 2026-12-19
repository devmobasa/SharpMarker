using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed class ToolbarScalePaintingTests
{
    private static readonly Size2 Output = new( 1280, 800 );

    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    [Theory]
    [InlineData( 0.5f, 1f )]
    [InlineData( 1.5f, 1f )]
    [InlineData( 2f, 1f )]
    [InlineData( 0.5f, 2f )]
    [InlineData( 1.5f, 2f )]
    [InlineData( 2f, 2f )]
    [InlineData( 0.5f, 5f / 3f )]
    [InlineData( 1.5f, 5f / 3f )]
    [InlineData( 2f, 5f / 3f )]
    [Trait( "Category", "Linux" )]
    public void ToolbarAndSettingsHaveStablePixelsOnTopOfOutputScaling( float scale, float outputScale )
    {
        PaintGolden( scale, outputScale, TokenNames.Settings );
    }

    [Theory]
    [InlineData( 0.5f, "picker" )]
    [InlineData( 1.5f, "picker" )]
    [InlineData( 2f, "picker" )]
    [InlineData( 0.5f, "feel" )]
    [InlineData( 1.5f, "feel" )]
    [InlineData( 2f, "feel" )]
    [Trait( "Category", "Linux" )]
    public void ColorAndPenFeelPopoversHaveStableScaledPixels( float scale, string pane ) => PaintGolden( scale, 1, pane );

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void ScaleReloadDamageMatchesAFreshFullRepaint( float outputScale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = new SKBitmap( ( int ) MathF.Round( Output.Width * outputScale ), ( int ) MathF.Round( Output.Height * outputScale ) );
        using var expected = new SKBitmap( actual.Info );
        var app = Start( 1, text );
        composer.Render( actual, app.Build( ), new( Output ), outputScale );
        foreach ( var scale in new[] { 2f, 0.5f, 1.5f } )
        {
            app.ApplyConfiguration( new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } } );
            var nodes = app.Build( );
            composer.Render( actual, nodes, new( Output ), outputScale );
            using var fresh = new FrameComposer( text );
            fresh.Render( expected, nodes, new( Output ), outputScale );
            Assert.Equal( expected.Bytes, actual.Bytes );
        }
    }

    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void ScalingAddsNoPaintAllocationsToAWarmedStyleStrip( float scale )
    {
        // Compare in the same exclusive lane as the frame budgets. A paint object made per node and frame would add far more than
        // the 2% allowed here.
        var baseline = PaintAllocations( 1 );
        var scaled = PaintAllocations( scale );
        Assert.True( scaled <= baseline + baseline / 50, $"Scaled painting allocated {scaled} bytes; unscaled painting allocated {baseline} bytes." );
    }

    private static long PaintAllocations( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( ( int ) Output.Width, ( int ) Output.Height );
        using var canvas = new SKCanvas( pixels );
        canvas.Scale( scale );
        var app = new InteractionController( new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } },
            new ManualTimeProvider( ), text, new( 3840, 2160 ) );
        var nodes = app.Build( ).Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).ToArray( );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            foreach ( var node in nodes )
            {
                painter.Paint( canvas, node );
            }
        }

        return AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                foreach ( var node in nodes )
                {
                    painter.Paint( canvas, node );
                }
            }
        } );
    }

    private static void PaintGolden( float scale, float outputScale, string pane )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var app = Start( scale, text );
        var grip = app.Build( ).Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip );
        Assert.Equal( 36 * scale, grip.Bounds.Width, 0.01f );
        if ( pane == TokenNames.Settings )
        {
            app.OpenToolbarMenu( TokenNames.Settings, grip.Bounds );
        }
        else if ( pane == "picker" )
        {
            app.OpenColorPicker( );
            var picker = app.Build( ).Single( node => node.Payload is ColorPickerVisual );
            Assert.Equal( PickerRegions.Height / 300, picker.Bounds.Height / picker.Bounds.Width, 0.001f );
        }
        else
        {
            var feel = app.Build( ).Single( node => node.Payload is WidgetVisual { Label: "Pen feel" } ).Bounds.Center;
            app.Handle( new PointerButton( 0, feel, MouseButton.Left, true, Modifiers.None ) );
            app.Handle( new PointerButton( 0, feel, MouseButton.Left, false, Modifiers.None ) );
        }

        var frame = app.Build( );
        using var pixels = new SKBitmap( ( int ) MathF.Round( Output.Width * outputScale ), ( int ) MathF.Round( Output.Height * outputScale ),
            SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( pixels, frame, new( Output ), outputScale );
        var filename = string.Create( CultureInfo.InvariantCulture, $"toolbar-scale-{scale}-{pane}-{outputScale:0.###}.png" );
        GoldenTests.Compare( filename, pixels );
    }

    private static InteractionController Start( float scale, ITextLayoutEngine text ) => new(
        new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } }, new ManualTimeProvider( ), text, Output );
}
