using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ToolbarStepPaintingTests
{
    private static readonly Size2 Output = new( 800, 1000 );

    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [Trait( "Category", "Linux" )]
    public void CanvasWithStepRowsAndPaceHasStablePixels( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = new SKBitmap( ( int ) Output.Width * scale, ( int ) Output.Height * scale );
        var app = Open( text );
        composer.Render( pixels, app.Build( ), app.State.Viewport, scale );

        GoldenTests.Compare( "toolbar-steps-" + scale + ".png", pixels );
    }

    /// <summary>
    /// Two long shortcuts on each step command do not fit the row, so their labels are shortened; once warmed, that allocates nothing
    /// either.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RepaintingTheWarmedStepSectionDoesNotAllocate( bool longShortcuts )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( ( int ) Output.Width, ( int ) Output.Height );
        using var canvas = new SKCanvas( pixels );
        var nodes = StepNodes( Open( text, longShortcuts ) );
        for ( var frame = 0; frame < WarmupPaints; frame++ )
        {
            Paint( painter, canvas, nodes );
        }

        foreach ( var node in nodes )
        {
            var bytes = AllocationMeasurement.Minimum( ( ) =>
            {
                for ( var frame = 0; frame < MeasuredPaints; frame++ )
                {
                    painter.Paint( canvas, node );
                }
            } );

            Assert.True( bytes == 0, $"{node.Key.Owner} allocated {bytes} bytes." );
        }
    }

    private static void Paint( ChromePainter painter, SKCanvas canvas, DisplayNode[] nodes )
    {
        foreach ( var node in nodes )
        {
            painter.Paint( canvas, node );
        }
    }

    private static DisplayNode[] StepNodes( InteractionController app ) => app
        .Build( )
        .Where( node => node.Key.Owner.StartsWith( "toolbar-popup:step", StringComparison.Ordinal ) ||
                        node.Key.Owner is "toolbar-popup:edit.custom-undo" or "toolbar-popup:edit.custom-redo" )
        .ToArray( );

    private static InteractionController Open( ITextLayoutEngine text, bool longShortcuts = false )
    {
        var config = new AppConfig { Toolbar = new( ) { StepSection = true, StepDelay = true } };
        if ( longShortcuts )
        {
            config = config with { Keybindings = LongShortcuts( config ) };
        }

        config = Scenario.StillToolbar( config );
        var app = new InteractionController( config, new ManualTimeProvider( ), text, Output );
        app.OpenToolbarMenu( "canvas", new( 300, 50, 340, 84 ) );

        return app;
    }

    private static ImmutableDictionary<CommandId, ImmutableArray<string>> LongShortcuts( AppConfig config ) => config
        .Keybindings.SetItem( new( CommandIds.EditCustomUndo ), ["Ctrl+Alt+Shift+U", "Ctrl+Alt+Shift+Backspace"] )
        .SetItem( new( CommandIds.EditCustomRedo ), ["Ctrl+Alt+Shift+R", "Ctrl+Alt+Shift+Insert"] );
}
