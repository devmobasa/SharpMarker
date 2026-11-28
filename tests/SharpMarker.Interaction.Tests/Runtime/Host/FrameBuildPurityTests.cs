using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every entry point settles what it changed before it returns, so a frame only draws: building it again builds the same nodes and tells
/// nothing, with the drag-tool badge showing, Spotlight on and a notice up. Surface by surface, a frame or a wake query leaves what the
/// settle left: the status line, the command panel, a copy flash and the activity list.
/// </summary>
public sealed class FrameBuildPurityTests
{
    [Fact]
    public void PlainHoverConsumesMotionWithoutRepaintingButSpotlightMotionRepaints( )
    {
        var scenario = Scenario.StartCanvas( );
        scenario.Move( 300, 300 );
        var motion = new PointerMoved( 0, new( 400, 300 ), PointerButtons.None, Modifiers.None );
        var hover = scenario.App.Handle( motion );
        Assert.True( hover.Handled );
        Assert.False( hover.RequestsFrame );
        Assert.Contains( hover.Effects, effect => effect is SetCursor );

        scenario.Command( CommandNames.ToggleSpotlight );
        Assert.True( scenario.App.Handle( motion with { Position = new( 420, 300 ) } ).RequestsFrame );
    }

    [Fact]
    public void BuildingAFrameAgainBuildsTheSameNodesAndTellsNothing( )
    {
        var config = Scenario.StillToolbar( ) with { Overlay = new( ) { SpotlightMagnification = 2 } };
        var s = Scenario
            .Start( config, size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleSpotlight )
            .Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );

        var notice = s.App.State.Notices.Text;
        var first = s.App.Build( );
        var second = s.App.Build( );

        Assert.Contains( first, node => node.Key.Owner == "drag-tool:badge" );
        Assert.NotNull( notice );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( first.Length, second.Length );
        for ( var index = 0; index < first.Length; index++ )
        {
            Assert.Equal( first[index].Key, second[index].Key );
            Assert.Equal( first[index].Bounds, second[index].Bounds );
            Assert.Equal( first[index].Payload, second[index].Payload );
        }
    }

    /// <summary>A status line made display-only lets go of a pending tooltip at the settle, so building the frame changes no wake.</summary>
    [Fact]
    public void ADisplayOnlyStatusLineDropsItsTooltipAtTheSettleAndTheFrameChangesNoWake( )
    {
        var config = Scenario.StillToolbar( ) with { Overlay = new( ) { ControlsDodge = false } };
        var s = Scenario.Start( config, size: new( 1600, 900 ) );
        var status = Assert.IsType<StatusVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.Status )
            .Payload );

        var part = status.Parts.First( part => part.Segment.Action != StatusAction.None && part.Segment.Tooltip is not null );
        s.Move( part.Hit.Center.X, part.Hit.Center.Y );
        Assert.Equal( TimeSpan.FromMilliseconds( 250 ), s.App.NextDelay( ) );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { StatusBarInteractive = false } } );

        var wake = s.App.NextDelay( );
        var first = s.App.Build( );

        Assert.Equal( wake, s.App.NextDelay( ) );
        AssertSameNodes( first, s.App.Build( ) );
    }

    /// <summary>Only the settle lays the command panel out again, so a frame or a dodge reading it keeps its live preview and its press.</summary>
    [Fact]
    public void TheCommandPanelKeepsItsLivePreviewAndPressWhenAFrameOrADodgeReadsIt( )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Toolbar = new( ) { IdleFade = false } };
        var s = Scenario.Start( config );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( PaletteCommandNames.Colour ).Label )
            .Key( TestKeys.Enter );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Label: "Colour: Green · #43D951" } )
            .Bounds.Center;

        s
            .Move( row.X, row.Y )
            .Advance( 150 )
            .Press( row.X, row.Y );

        var preview = s.App.State.PreviewTools;
        var captured = s.App.Router.Captured;
        var first = s.App.Build( );

        Assert.NotNull( preview );
        Assert.NotNull( captured );
        AssertSameNodes( first, s.App.Build( ) );
        Assert.Same( preview, s.App.State.PreviewTools );
        Assert.Equal( captured, s.App.Router.Captured );
    }

    /// <summary>A copy flash that reduced motion snapped is snapped at the settle; reading its wake or building it moves nothing.</summary>
    [Fact]
    public void ASnappedCopyFlashKeepsItsWakeWhenItIsReadOrBuilt( )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario
            .Start( config )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 200 )
            .Move( 360, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Key( TestKeys.CtrlC )
            .Key( TestKeys.CtrlC, false );

        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s
            .Complete( copy, new CopiedShapes( s.Scene.Id, copy.Shapes, false, true ) )
            .Advance( 100 );

        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );

        var wake = s.App.NextDelay( );
        var first = s.App.Build( );

        Assert.Equal( TimeSpan.FromMilliseconds( 250 ), wake );
        Assert.Equal( wake, s.App.NextDelay( ) );
        AssertSameNodes( first, s.App.Build( ) );
        Assert.Contains( first, node => node.Payload is CopyFlashVisual { Opacity: 1 } );
    }

    /// <summary>The activity list lays its rows out as a memo of what it shows; a second frame finds it laid out and moves no wake.</summary>
    [Fact]
    public void TheActivityListBuiltAgainMovesNoWake( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.SaveCanvasPng )
            .Command( CommandNames.ShowActivity );

        var first = s.App.Build( );
        var wake = s.App.NextDelay( );

        Assert.Contains( first, node => node.Key.Owner == "activity" );
        AssertSameNodes( first, s.App.Build( ) );
        Assert.Equal( wake, s.App.NextDelay( ) );
    }

    private static void AssertSameNodes( ImmutableArray<DisplayNode> first, ImmutableArray<DisplayNode> second )
    {
        Assert.Equal( first.Length, second.Length );
        for ( var index = 0; index < first.Length; index++ )
        {
            Assert.Equal( first[index].Key, second[index].Key );
            Assert.Equal( first[index].Bounds, second[index].Bounds );
            Assert.Equal( first[index].Payload, second[index].Payload );
        }
    }
}
