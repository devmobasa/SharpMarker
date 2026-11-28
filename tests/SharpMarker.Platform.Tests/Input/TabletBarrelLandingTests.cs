using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TabletBarrelLandingTests
{
    private const string SelectCommand = "tool.select";

    private const string PenCommand = "tool.pen";

    [Fact]
    public void ABarrelHeldDuringRefusedHoverAppliesAtTheFreshLanding( )
    {
        using var f = TabletLandingTests.Create( pinned: true );
        f.Controller.Execute( SelectCommand );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Button = (0x14c, true) } );
        f.Flush( );
        Assert.Equal( Tool.Select, f.Controller.State.Session.Tools.CurrentTool );
        f.Controller.Execute( PenCommand );
        f.Server.TabletFrame( tool, new( ) { Down = true } );
        f.Flush( );

        Assert.Equal( "A", f.Controller.State.ActiveOutputName );
        Assert.Equal( Tool.Eraser, f.Controller.State.Session.Tools.CurrentTool );
        Assert.True( f.Controller.State.HasPreview );
        f.Server.TabletFrame( tool, new( ) { Down = false, Button = (0x14c, false) } );
        f.Flush( );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.Empty( f.Controller.State.Scene.Shapes );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( 0x14b )]
    [InlineData( 0x14c )]
    public void ARefusedBarrelReleasedBeforeLandingNeverRunsLater( uint button )
    {
        using var f = TabletLandingTests.Create( pinned: true );
        f.Controller.Execute( SelectCommand );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Button = (button, true) } );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Button = (button, false) } );
        f.Flush( );
        f.Controller.Execute( PenCommand );
        f.Server.TabletFrame( tool, new( ) { Position = (120, 180) } );
        f.Flush( );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.DoesNotContain( f.Controller.Build( ), node => node.Payload is RadialMenuVisual );
        f.Server.TabletFrame( tool, new( ) { Down = true } );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        f.Flush( );

        Assert.IsType<StrokeShape>( Assert.Single( f.Controller.State.Scene.Shapes ) );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.DoesNotContain( f.Controller.Build( ), node => node.Payload is RadialMenuVisual );
        Assert.Equal( "A", f.Controller.State.ActiveOutputName );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void AStillHeldRefusedPrimaryBarrelUsesItsConfiguredHoldBindingAtLandingOnly( )
    {
        using var f = TabletLandingTests.Create( pinned: true );
        var config = f.Controller.State.Config;
        f.Controller.ApplyConfiguration( config with { Keybindings = config.Keybindings.SetItem( new( "tool.hold-eraser" ), ["StylusPrimary"] ) } );
        f.Controller.Execute( SelectCommand );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Button = (0x14b, true) } );
        f.Flush( );
        f.Controller.Execute( PenCommand );
        f.Server.TabletFrame( tool, new( ) { Position = (120, 180) } );
        f.Flush( );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.DoesNotContain( f.Controller.Build( ), node => node.Payload is RadialMenuVisual );
        f.Server.TabletFrame( tool, new( ) { Down = true } );
        f.Flush( );

        Assert.Equal( Tool.Eraser, f.Controller.State.Session.Tools.CurrentTool );
        Assert.True( f.Controller.State.HasPreview );
        f.Server.TabletFrame( tool, new( ) { Down = false, Button = (0x14b, false) } );
        f.Flush( );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.Empty( f.Controller.State.Scene.Shapes );
        Assert.Null( f.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ARefusedHoldDoesNotSurviveProximityLossOrToolRemoval( bool remove )
    {
        using var f = TabletLandingTests.Create( pinned: true );
        f.Controller.Execute( SelectCommand );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Button = (0x14c, true) } );
        f.Flush( );
        if ( remove )
        {
            f.Server.RemoveTabletTree( tool );
            f.Flush( );
            f.Server.AddTabletTree( );
            f.Flush( );
            tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        }
        else
        {
            f.Server.TabletFrame( tool, new( ) { Near = false } );
            f.Flush( );
        }

        f.Controller.Execute( PenCommand );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "B", Down = true } );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        f.Flush( );

        Assert.IsType<StrokeShape>( Assert.Single( f.Controller.State.Scene.Shapes ) );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.Null( f.Server.Failure );
    }

    [Fact]
    public void AnExplicitToolChoiceStillOverridesAnAlreadyAdmittedHoldOnTheToolbarMonitor( )
    {
        using var f = TabletLandingTests.Create( pinned: true );
        f.Server.AddTabletTree( );
        f.Flush( );
        var tool = Assert.IsType<FakeTabletTree>( f.Server.TabletTree );
        f.Server.TabletFrame( tool, new( ) { Near = true, Position = (100, 180), OutputName = "A", Button = (0x14c, true) } );
        f.Flush( );
        Assert.Equal( Tool.Eraser, f.Controller.State.Session.Tools.CurrentTool );
        f.Controller.Execute( PenCommand );
        f.Server.TabletFrame( tool, new( ) { Down = true } );
        f.Flush( );
        f.Server.TabletFrame( tool, new( ) { Position = (200, 200), Down = false } );
        f.Flush( );

        Assert.IsType<StrokeShape>( Assert.Single( f.Controller.State.Scene.Shapes ) );
        Assert.Equal( Tool.Pen, f.Controller.State.Session.Tools.CurrentTool );
        Assert.Null( f.Server.Failure );
    }
}
