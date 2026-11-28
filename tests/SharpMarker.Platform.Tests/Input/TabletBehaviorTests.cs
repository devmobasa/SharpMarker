using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletBehaviorTests
{
    [Fact]
    public void TheDefaultPrimaryButtonOpensTheRadialMenuAtTheNativeStylusPosition( )
    {
        var s = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (350, 250), Button = (0x14b, true) } );
        var menu = Assert.Single( s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<RadialMenuVisual>( ) );

        Assert.Equal( new Point2( 350, 250 ), menu.Center );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ARemovedToolCancelsItsEraserStrokeAndClearsTheLostBarrelRelease( )
    {
        var s = Scenario.Start( );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var tool = client.AddTree( );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200), Pressure = 0, Down = true } );
        client.Frame( tool, new( ) { Position = (200, 200), Pressure = 65535 } );
        client.Frame( tool, new( ) { Down = false } );
        var ink = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( new float[] { .25f, 1 }, ink.Pressure!.Value );
        client.Frame( tool, new( ) { Position = (150, 200), Button = (0x14c, true) } );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        client.Frame( tool, new( ) { Down = true } );
        Assert.True( s.App.State.HasPreview );
        client.Compositor.RemoveTabletTree( tool );
        client.Roundtrip( );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.False( s.App.State.HasPreview );
        Assert.Same( ink, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void TheEraserEndAndSecondaryButtonShareOneTemporaryTool( )
    {
        var s = Scenario.Start( ).Command( CommandNames.EnterStickyNoteMode );
        using var client = new TabletClient( );
        client.Input = input => s.App.Handle( input );
        var tool = client.AddTree( eraser: true );
        client.Frame( tool, new( ) { Near = true, Position = (100, 200) } );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        client.Frame( tool, new( ) { Button = (0x14c, true) } );
        client.Frame( tool, new( ) { Button = (0x14c, false) } );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        client.Frame( tool, new( ) { Near = false } );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.True( s.App.State.StickyNoteArmed );
    }
}
