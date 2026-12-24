using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class ToolbarInkTests
{
    [Theory]
    [InlineData( 160, 800 )]
    [InlineData( 179, 240 )]
    public void SmallOutputsUseRestoreInsteadOfShrinkingTheIconHitAreas( int width, int height )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = Start( ToolbarLayout.Regular, width, false, text );
        app.ResizeViewport( new( width, height ) );
        var nodes = app.Build( ).Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).ToArray( );
        var restore = Assert.Single( nodes, node => node.Key.Owner == "toolbar:recover" );
        Assert.Equal( 64, restore.Bounds.Width );
        Assert.Equal( 32, restore.Bounds.Height );
        Assert.DoesNotContain( nodes, node => node.Payload is WidgetVisual { IconKey: not null } );
    }

    [Theory]
    [InlineData( 400, 240, false, 98 )]
    [InlineData( 800, 480, false, 98 )]
    [InlineData( 960, 600, false, 98 )]
    [InlineData( 960, 600, true, 90 )]
    public void FullToolbarKeepsItsPreviousHeightAndCoreToolsOnNarrowOutputs( int width, int height, bool showsSlots, int bottom )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var app = new InteractionController( new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } },
            new SharpMarker.TestSupport.ManualTimeProvider( ), text, new( width, height ) );

        // The five slots, which show once a style is saved, fill this output from edge to edge; the save button before them leaves a margin.
        if ( showsSlots )
        {
            app.Execute( PresetSlotCommands.Save( 1 ) );
        }

        var nodes = app.Build( ).Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).ToArray( );
        Assert.DoesNotContain( nodes, node => node.Key.Owner == "toolbar:recover" );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:tool.select" );
        Assert.Contains( nodes, node => node.Key.Owner == TestNodeNames.ToolbarPen );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:tool.eraser" );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:overflow" );
        Assert.Equal( bottom, nodes.Max( node => node.Bounds.Bottom ), 1f );

        output.WriteLine( $"{width}×{height}: toolbar bottom {nodes.Max( node => node.Bounds.Bottom )}" );
    }

    private static void AssertSpacing( ChromePainter painter, DisplayNode[] nodes, float scale, int width )
    {
        var panels = nodes.Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.Panel } ).ToArray( );
        if ( nodes.Any( node => node.Key.Owner == "toolbar:recover" ) )
        {
            Assert.DoesNotContain( nodes, node => node.Payload is WidgetVisual { IconKey: not null } );

            return;
        }

        if ( panels.Length == 0 )
        {
            return;
        }

        var top = panels.Min( node => node.Bounds.Top );
        var islands = panels.Where( node => node.Bounds.Top == top ).OrderBy( node => node.Bounds.Left ).ToArray( );
        foreach ( var island in islands )
        {
            var buttons = ButtonsInside( nodes, island.Bounds );
            Assert.NotEmpty( buttons );
            Assert.Equal( 0, buttons[0].Bounds.Left - island.Bounds.Left, 0.01f );
            Assert.Equal( 0, island.Bounds.Right - buttons[^1].Bounds.Right, 0.01f );
            foreach ( var button in buttons )
            {
                Assert.Equal( 0, button.Bounds.Top - island.Bounds.Top, 0.01f );
                Assert.Equal( 0, island.Bounds.Bottom - button.Bounds.Bottom, 0.01f );
                Assert.True( button.Bounds.Width >= 36 && button.Bounds.Height == 42, button.Key.Owner );
                if ( button.Payload is WidgetVisual widget )
                {
                    AssertSelectionPlate( painter, button, widget with { Checked = true }, scale );
                }
            }

            for ( var index = 1; index < buttons.Length; index++ )
            {
                Assert.Equal( 0, buttons[index].Bounds.Left - buttons[index - 1].Bounds.Right, 0.01f );
            }

            Assert.Equal( buttons.Length * buttons[0].Bounds.Width, island.Bounds.Width, 0.01f );

            AssertPanelPixels( painter, island, scale );
        }

        for ( var index = 1; index < islands.Length; index++ )
        {
            Assert.Equal( 6, islands[index].Bounds.Left - islands[index - 1].Bounds.Right, 0.01f );
        }

        foreach ( var style in panels.Where( node => node.Bounds.Top > top ) )
        {
            AssertStyleSpacing( nodes, style );
            Assert.Equal( 6, style.Bounds.Top - islands[0].Bounds.Bottom, 0.01f );
            AssertPanelPixels( painter, style, scale );
        }

        foreach ( var node in nodes )
        {
            Assert.InRange( node.Bounds.Left, 0, width );
            Assert.InRange( node.Bounds.Right, 0, width );
        }
    }

    private static void AssertStyleSpacing( DisplayNode[] nodes, DisplayNode panel )
    {
        var controls = ButtonsInside( nodes, panel.Bounds );
        Assert.NotEmpty( controls );
        Assert.Equal( 4, controls[0].Bounds.Left - panel.Bounds.Left, 0.01f );
        Assert.Equal( 4, panel.Bounds.Right - controls[^1].Bounds.Right, 0.01f );
        foreach ( var control in controls )
        {
            Assert.Equal( 4, control.Bounds.Top - panel.Bounds.Top, 0.01f );
            Assert.Equal( 4, panel.Bounds.Bottom - control.Bounds.Bottom, 0.01f );
            Assert.Equal( 34, control.Bounds.Height, 0.01f );
        }

        for ( var index = 1; index < controls.Length; index++ )
        {
            Assert.Equal( 0, controls[index].Bounds.Left - controls[index - 1].Bounds.Right, 0.01f );
        }
    }

    private static void AssertSelectionPlate( ChromePainter painter, DisplayNode button, WidgetVisual widget, float scale )
    {
        var selected = widget with
        {
            Label = "",
            IconKey = null,
            Shortcut = null,
            Opens = false
        };

        var plain = selected with { Checked = false };
        var plate = DifferenceBounds( painter, button with { Payload = selected }, button with { Payload = plain }, scale );
        Assert.InRange( MathF.Abs( plate.Left - (button.Bounds.Left + 3) * scale ), 0, 1 );
        Assert.InRange( MathF.Abs( plate.Right - (button.Bounds.Right - 3) * scale ), 0, 1 );
        Assert.InRange( MathF.Abs( plate.Top - (button.Bounds.Top + 3) * scale ), 0, 1 );
        Assert.InRange( MathF.Abs( plate.Bottom - (button.Bounds.Bottom - 3) * scale ), 0, 1 );
    }

    private static DisplayNode[] ButtonsInside( DisplayNode[] nodes, Rect2 bounds ) => nodes
        .Where( node => node.Payload is WidgetVisual { Kind: not WidgetKind.Panel } &&
                        node.Bounds.Left >= bounds.Left && node.Bounds.Right <= bounds.Right &&
                        node.Bounds.Top >= bounds.Top && node.Bounds.Bottom <= bounds.Bottom )
        .OrderBy( node => node.Bounds.Left )
        .ToArray( );

    /// <summary>The plate's opaque centre scan must agree with the layout, including the grip island.</summary>
    private static void AssertPanelPixels( ChromePainter painter, DisplayNode panel, float scale )
    {
        using var bitmap = Paint( painter, [panel], scale );
        var y = ( int ) (panel.Bounds.Center.Y * scale);
        var left = bitmap.Width;
        var right = 0;
        for ( var x = 0; x < bitmap.Width; x++ )
        {
            if ( bitmap.GetPixel( x, y ).Alpha >= 128 )
            {
                left = Math.Min( left, x );
                right = x + 1;
            }
        }

        Assert.InRange( MathF.Abs( left - panel.Bounds.Left * scale ), 0, 1 );
        Assert.InRange( MathF.Abs( right - panel.Bounds.Right * scale ), 0, 1 );
    }

    private static void AssertBadges( ChromePainter painter, DisplayNode node, WidgetVisual widget, float scale )
    {
        var badges = widget with { IconKey = null };
        var empty = badges with { Label = "", Color = null };
        var ink = DifferenceBounds( painter, node with { Payload = badges }, node with { Payload = empty }, scale );
        AssertInside( ink, node.Bounds, scale );
    }
}
