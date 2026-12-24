using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ToolbarControlInteractionTests
{
    [Fact]
    public void OutsideNumericEntryKeepsToolbarAndKeyboardFocusWorks( )
    {
        var s = Scenario.Start( );
        var width = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:width" );

        s
            .Press( width.Bounds.Right - 8, width.Bounds.Center.Y )
            .Release( )
            .Text( "12" )
            .Press( 790, 590 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Toolbar, s.Surfaces );
        Assert.Equal( 12, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s.Key( TestKeys.ShiftF8 );
        Assert.NotNull( Assert.IsAssignableFrom<WidgetSurface>( s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Toolbar ) )
            .Focus );
    }

    private static DisplayNode Focus( Scenario s, string panel ) => s
        .App.Build( )
        .Single( node => node.Key.Owner.StartsWith( panel + ":", StringComparison.Ordinal ) &&
                         node.Payload is WidgetVisual { Focused: true } visual &&
                         (panel != "palette" || visual.Kind == WidgetKind.Command) );

    [Fact]
    public void ToolbarAndPanelsHaveAContinuousIslandBehindCells( )
    {
        var s = Scenario.Start( );
        var frame = s.App.Build( );
        Assert.Contains( frame, node => node.Payload is WidgetVisual { Kind: WidgetKind.Panel } &&
                                        node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) );
    }

    [Fact]
    public void StylePillShowsItsColorAndSliderUnits( )
    {
        var s = Scenario.Start( );
        var frame = s.App.Build( );
        Assert.IsType<WidgetVisual>( frame.Single( node => node.Key.Owner == "toolbar:picker" )
            .Payload );

        Assert.NotNull( (( WidgetVisual ) frame.Single( node => node.Key.Owner == "toolbar:picker" )
            .Payload).Color );

        var opacity = (( WidgetVisual ) frame.Single( node => node.Key.Owner == "toolbar:opacity" )
            .Payload).Slider!;

        Assert.Equal( 100, opacity.DisplayScale );
    }

    [Fact]
    public void UnknownToolbarPaneFailsLoudly( )
    {
        var app = Scenario.Start( );
        Assert.Throws<ArgumentException>( ( ) => app.App.OpenToolbarMenu( "missing", new( 200, 100, 230, 120 ) ) );
    }

    [Theory]
    [InlineData( 800, CommandNames.EnterPenMode )]
    [InlineData( 1200, CommandNames.EnterPenMode )]
    [InlineData( 800, CommandNames.EnterTextMode )]
    public void ToolbarSliderLengthIsStableAcrossWindowsAndTools( int width, string tool )
    {
        var app = Scenario
            .Start( size: new( width, 600 ) )
            .Command( tool );

        var sliders = app
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Slider: not null } )
            .ToArray( );

        Assert.NotEmpty( sliders );
        Assert.All( sliders, node =>
        {
            Assert.Equal( Slider.CompactWidth, node.Bounds.Width );
            Assert.Equal( 4, Slider.CompactTrack( node.Bounds ).Left - Slider.KnobRadius - node.Bounds.Left, 0.01f );
            Assert.Equal( 96, Slider.CompactTrack( node.Bounds )
                .Width );
        } );
    }

    [Fact]
    public void ToolbarSeparatesIslandsAndMarksTheActiveTool( )
    {
        var s = Scenario.Start( size: new( 1280, 720 ) );
        var nodes = s.App.Build( );
        var panels = nodes
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Kind: WidgetKind.Panel } )
            .ToArray( );

        Assert.True( panels.Length >= 4 );
        Assert.Contains( nodes, node => node.Key.Owner == TestNodeNames.ToolbarPen && node.Payload is WidgetVisual { Checked: true } );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:layout" );
        Assert.All( panels, panel => Assert.True( panel.Bounds.Width < 900 ) );
    }

    [Fact]
    public void LayoutButtonOpensChoicesInsteadOfChangingTheLayoutImmediately( )
    {
        var s = Scenario.Start( );
        var before = s.App.State.Toolbar.Layout;
        Click( s, "toolbar:layout" );
        Assert.Equal( before, s.App.State.Toolbar.Layout );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Simple" } );
    }

    private static void Click( Scenario s, string owner )
    {
        var node = s
            .App.Build( )
            .Single( item => item.Key.Owner == owner );

        s
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }

    [Fact]
    public void GrabbingWithinNinePixelsOfWidthKnobDoesNotJumpItsValue( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) );
        var node = scenario
            .App.Build( )
            .Single( n => n.Key.Owner == "toolbar:width" );

        var visual = Assert.IsType<WidgetVisual>( node.Payload ).Slider!;

        var track = Slider.CompactTrack( node.Bounds );
        var knob = track.Left + visual.Fraction * track.Width;
        var before = scenario.Session.Tools.StyleFor( SharpMarker.Domain.Tool.Pen ).Width;

        scenario
            .Press( knob + 8, track.Top )
            .Release( );

        Assert.Equal( before, scenario.Session.Tools.StyleFor( SharpMarker.Domain.Tool.Pen )
            .Width );
    }

    [Fact]
    public void ToolbarDoesNotCaptureTheBlankAreaBesideItsStyleIsland( )
    {
        var scenario = Scenario.Start( size: new( 1920, 1080 ) );
        var nodes = scenario.App.Build( );
        var width = nodes.Single( n => n.Key.Owner == "toolbar:width" );
        var grip = nodes.Single( n => n.Key.Owner == TestNodeNames.ToolbarGrip );
        var last = nodes
            .Where( n => n.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && n.Bounds.Top == grip.Bounds.Top )
            .Max( n => n.Bounds.Right );

        scenario
            .Press( last - 2, width.Bounds.Center.Y )
            .Move( last + 30, width.Bounds.Center.Y + 20 )
            .Release( );

        Assert.Single( scenario.Scene.Shapes );
    }
}
