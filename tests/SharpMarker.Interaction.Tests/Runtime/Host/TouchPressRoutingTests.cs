using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchPressRoutingTests
{
    [Theory]
    [InlineData( CommandNames.UndoAllDelayed )]
    [InlineData( CommandNames.ReplayDrawing )]
    public void APlaybackGuardIsOrdinaryWithoutStoppingPlaybackUntilTheRoutedPress( string command )
    {
        var s = Scenario.StartCanvas( new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } } );
        for ( var index = 0; index < 3; index++ )
        {
            s
                .Press( 200 + index * 60, 200 )
                .Move( 230 + index * 60, 240 )
                .Release( );
        }

        s.Command( command );
        var session = s.Session;
        var notice = s.App.State.Notices.Text;
        var replay = s.App.State.Replay;

        Assert.Equal( TouchPressPolicy.Ordinary, s.App.ClassifyTouchPress( new( 500, 300 ), Modifiers.None ) );
        Assert.Same( session, s.Session );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( replay, s.App.State.Replay );
        Assert.Null( s.App.Router.Captured );

        s.Advance( 600 );
        if ( command == CommandNames.UndoAllDelayed )
        {
            Assert.Equal( 2, s.Scene.Shapes.Length );
        }
        else
        {
            Assert.NotNull( s.App.State.Replay );
        }

        var scene = s.Scene;
        s.Press( 500, 300 );
        Assert.Null( s.App.Router.Captured );
        Assert.Null( s.App.State.Replay );
        if ( command == CommandNames.UndoAllDelayed )
        {
            Assert.Equal( "Playback stopped", s.App.State.Notices.Text );
        }

        s.Advance( 600 );
        Assert.Same( scene, s.Scene );
        Assert.Equal( TouchPressPolicy.Provisional, s.App.ClassifyTouchPress( new( 500, 300 ), Modifiers.None ) );
    }

    [Fact]
    public void PassthroughDropsAnOrdinaryPressWithoutClassificationChangingOwnership( )
    {
        var s = Scenario.StartCanvas( );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Assert.True( s.App.PassingThrough );
        var session = s.Session;
        var drawing = s.App.State.Drawing;
        var notice = s.App.State.Notices.Text;

        Assert.Equal( TouchPressPolicy.Ordinary, s.App.ClassifyTouchPress( new( 500, 300 ), Modifiers.None ) );
        Assert.Same( session, s.Session );
        Assert.Equal( drawing, s.App.State.Drawing );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.True( s.App.PassingThrough );
        s.Press( 500, 300 );
        Assert.Null( s.App.Router.Captured );
        Assert.Same( session, s.Session );

        s
            .Release( )
            .Command( CommandNames.PassthroughDrawToggle );

        Assert.False( s.App.PassingThrough );
        Assert.Equal( TouchPressPolicy.Provisional, s.App.ClassifyTouchPress( new( 500, 300 ), Modifiers.None ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void APendingEraserTakeoverOrTextRestorationDefersWithoutChangingTheTool( bool restoring )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.hold-eraser" ), ["F12"] ) };
        var s = Scenario.StartCanvas( config );
        if ( restoring )
        {
            s
                .Command( CommandNames.EnterTextMode )
                .Key( "F12" );
        }

        s
            .Press( 600, 450 )
            .Move( 603, 453 )
            .Key( "F12", pressed: !restoring );

        s.App.Router.RetractPress( );
        var tool = s.Session.Tools.CurrentTool;
        var session = s.Session;
        var notice = s.App.State.Notices.Text;
        Assert.Equal( restoring ? Tool.Eraser : Tool.Pen, tool );

        Assert.Equal( TouchPressPolicy.Deferred, s.App.ClassifyTouchPress( new( 600, 450 ), Modifiers.None ) );
        Assert.Same( session, s.Session );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Null( s.App.Router.Captured );
        Assert.False( s.App.Router.ButtonsHeld );

        s.Press( 600, 450 );
        Assert.Equal( restoring ? Tool.Text : Tool.Eraser, s.Session.Tools.CurrentTool );
        s.Release( );
        if ( !restoring )
        {
            Assert.Equal( TouchPressPolicy.Provisional, s.App.ClassifyTouchPress( new( 600, 450 ), Modifiers.None ) );
        }
    }

    [Fact]
    public void ACanvasPressThatWouldUnfocusFindAndReturnToPassthroughIsDeferred( )
    {
        var s = Scenario.StartCanvas( );
        s.App.PassthroughSupported = true;
        s
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.FindText );

        var find = Assert.IsType<FindTextSurface>( s.App.State.Surfaces.Find<FindTextSurface>( ) );
        Assert.True( find.HasKeyboardFocus );
        Assert.False( s.App.PassingThrough );

        Assert.Equal( TouchPressPolicy.Deferred, s.App.ClassifyTouchPress( new( 600, 450 ), Modifiers.None ) );
        Assert.True( find.HasKeyboardFocus );
        Assert.False( s.App.PassingThrough );

        s.Press( 600, 450 );
        Assert.False( find.HasKeyboardFocus );
        Assert.True( s.App.PassingThrough );
        Assert.Null( s.App.Router.Captured );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void NoClaimOwnerGivesOrdinaryPolicy( )
    {
        var s = Scenario.StartCanvas( );
        var canvas = TouchPressPolicyTests.Canvas( s );
        s.App.State.Surfaces.Remove( canvas.Id );

        Assert.Equal( TouchPressPolicy.Ordinary, s.App.ClassifyTouchPress( new( 600, 450 ), Modifiers.None ) );
    }

    [Theory]
    [InlineData( "toolbar" )]
    [InlineData( "menu" )]
    [InlineData( "picker" )]
    [InlineData( "properties" )]
    public void OtherSurfacesKeepOrdinaryPointerPolicy( string surface )
    {
        var s = PanelScenario.Selected( );
        if ( surface == "picker" )
        {
            s.App.OpenColorPicker( );
        }
        else if ( surface != "toolbar" )
        {
            PanelScenario.Open( s, surface );
        }

        s.App.SettleVisualTransitions( );
        var nodes = s.App.Build( );
        var point = nodes.First( node => node.Key.Owner.StartsWith( surface + (surface == "picker" ? "" : ":"), StringComparison.Ordinal ) ).Bounds.Center;
        var session = s.Session;
        var selection = s.App.State.Selection;
        var notice = s.App.State.Notices.Text;
        var owner = s.App.Router.PointerOwner;
        var capture = s.App.Router.Captured;
        var version = s.App.State.Surfaces.Version;

        Assert.Equal( TouchPressPolicy.Ordinary,
            s.App.ClassifyTouchPress( point, Modifiers.None ) );
        Assert.Same( session, s.Session );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( owner, s.App.Router.PointerOwner );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( version, s.App.State.Surfaces.Version );
        Assert.Equal( nodes, s.App.Build( ) );
    }
}
