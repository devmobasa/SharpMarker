using global::Wayland;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletButtonOwnershipTests
{
    [Theory]
    [InlineData( false, Tool.Pen )]
    [InlineData( true, Tool.Eraser )]
    public void TheCompletedBarrelStateChoosesTheToolForASameFrameLanding( bool pressed, Tool expected )
    {
        var s = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200), Button = (0x14c, !pressed) } );
        client.Frame( tool, new( ) { Button = (0x14c, pressed), Down = true } );
        Assert.Equal( expected, s.Session.Tools.CurrentTool );
        client.Frame( tool, new( ) { Position = (200, 200), Down = false } );
        Assert.Equal( pressed ? 0 : 1, s.Scene.Shapes.Length );
    }

    [Fact]
    public void ABarrelReleaseBeforeAnExistingTipsUpStillFinishesTheEraserStroke( )
    {
        var s = Scenario.Start( ).Press( 100, 200 ).Move( 200, 200 ).Release( );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (150, 200), Button = (0x14c, true) } );
        client.Frame( tool, new( ) { Down = true } );
        client.Frame( tool, new( ) { Button = (0x14c, false), Down = false } );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( 2, s.UndoCount );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RemovingAMouseForgetsItsShortcutWithoutCancelingTabletInput( bool contact )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.hold-eraser" ), ["MouseBack"] ) };
        var s = Scenario.Start( config ).Press( 100, 200 ).Move( 200, 200 ).Release( );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var tool = client.AddTree( );
        client.Compositor.EnterPointer( 100, 200 );
        client.Roundtrip( );
        client.Frame( tool, new( ) { Near = true, Position = (150, 200) } );
        client.Seat.Mouse.OnButton( 1, 0, 0x113, WlPointer.ButtonStateEnum.Pressed );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        if ( contact )
        {
            client.Frame( tool, new( ) { Down = true } );
        }

        client.Compositor.SeatCapabilities( 2 );
        client.Roundtrip( );
        Assert.Single( client.Events.OfType<MouseShortcutsLost>( ) );
        Assert.DoesNotContain( client.Events, input => input is PointerButton { Button: MouseButton.Back, Pressed: false } );
        if ( contact )
        {
            Assert.True( s.App.State.HasPreview );
            Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
            client.Frame( tool, new( ) { Down = false } );
            Assert.Empty( s.Scene.Shapes );
        }
        else
        {
            Assert.Single( s.Scene.Shapes );
        }

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    /// <summary>Leaving reports a held side button lost, never released, with tablet input off or on and a pen hovering or not.</summary>
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void LeavingWithAHeldSideButtonForgetsItWithoutARelease( bool tablet, bool hovering )
    {
        using var client = new TabletClient( enabled: tablet );
        var tool = tablet ? client.AddTree( ) : null;
        client.Compositor.EnterPointer( 100, 200 );
        client.Roundtrip( );
        if ( hovering )
        {
            client.Frame( tool!, new( ) { Near = true, Position = (150, 200) } );
        }

        client.Seat.Mouse.OnButton( 1, 0, 0x113, WlPointer.ButtonStateEnum.Pressed );
        var start = client.Events.Count;
        client.Seat.Mouse.OnLeave( 2, client.Surface.Surface );
        client.Seat.Mouse.OnLeave( 3, client.Surface.Surface );
        var after = client.Events.Skip( start ).ToArray( );

        Assert.Single( after.OfType<MouseShortcutsLost>( ) );
        Assert.DoesNotContain( after, input => input is PointerButton or StylusProximity );
        Assert.Equal( !hovering, after.Any( input => input is PointerLeft ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AToolsDepartureClearsOnlyItsOwnBarrelHolders( bool bothHeld )
    {
        var s = Scenario.Start( ).Command( CommandNames.EnterStickyNoteMode );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var first = client.AddTree( );
        var second = client.AddTree( );
        client.Frame( first, new( ) { Near = true, Position = (100, 200), Button = (0x14c, true) } );
        client.Frame( second, new( ) { Near = true, Position = (200, 200), Button = bothHeld ? (0x14c, true) : null } );
        client.Frame( second, new( ) { Near = false } );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        client.Frame( first, new( ) { Button = (0x14c, false) } );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.True( s.App.State.StickyNoteArmed );
    }

    [Fact]
    public void ReleasingOneOfTwoBarrelsKeepsTheOtherHolderUntilItsOwnRelease( )
    {
        var s = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var first = client.AddTree( );
        var second = client.AddTree( );
        client.Frame( first, new( ) { Near = true, Position = (100, 200), Button = (0x14c, true) } );
        client.Frame( second, new( ) { Near = true, Position = (200, 200), Button = (0x14c, true) } );
        client.Frame( first, new( ) { Button = (0x14c, false) } );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        client.Frame( second, new( ) { Button = (0x14c, false) } );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }
}
