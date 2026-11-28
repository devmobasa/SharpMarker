using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ToolbarPreferenceInteractionTests
{

    [Theory]
    [InlineData( CommandNames.ToolbarLayoutSimple )]
    [InlineData( CommandNames.CycleToolbarDisplay )]
    [InlineData( CommandNames.ResetToolbarPosition )]
    public void ToolbarChangesEmitDurablePreferences( string command )
    {
        var s = Scenario
            .Start( )
            .Command( command );

        Assert.Equal( s.App.State.Toolbar, Assert.Single( s.Effects.OfType<SaveToolbar>( ) )
            .Config );
    }

    [Fact]
    public void NarrowToolbarKeepsCoreToolsAndMoreCanReachDroppedTools( )
    {
        var s = Scenario.Start( size: new( 400, 800 ) );
        var nodes = s.App.Build( );
        foreach ( var id in new[] { "tool.select", CommandIds.ToolPen, "tool.eraser" } )
        {
            Assert.Contains( nodes, node => node.Key.Owner == "toolbar:" + id );
        }

        var more = nodes.Single( node => node.Key.Owner == "toolbar:overflow" ).Bounds.Center;

        s
            .Press( more.X, more.Y )
            .Release( );

        var popup = Assert.IsAssignableFrom<ISurface>( s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.ToolbarPopup ) );
        s
            .Key( TestKeys.End )
            .Key( TestKeys.Home );

        var tools = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:tools" ).Bounds.Center;

        s
            .Press( tools.X, tools.Y )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:tool.rectangle" );
        s.Key( TestKeys.Escape );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
    }

    [Fact]
    public void FillTogglesBothDirections( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode );

        var fill = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:fill" ).Bounds.Center;

        s
            .Press( fill.X, fill.Y )
            .Release( );

        Assert.NotNull( s.Session.Tools.StyleFor( Tool.Rectangle )
            .Fill );

        s
            .Press( fill.X, fill.Y )
            .Release( );

        Assert.Null( s.Session.Tools.StyleFor( Tool.Rectangle )
            .Fill );
    }

    [Fact]
    public void GripSavesOnceOnReleaseAndShiftF8SavesDisplayRecovery( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Pinned = false } } );
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X, 40 )
            .Move( grip.X, 60 );

        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
        s.Release( );
        Assert.Single( s.Effects.OfType<SaveToolbar>( ) );
        s.Command( CommandNames.CycleToolbarDisplay );
        s.Effects.Clear( );
        s.Key( TestKeys.ShiftF8 );
        Assert.Single( s.Effects.OfType<SaveToolbar>( ) );
    }

    [Fact]
    public void ToolbarAvailabilityRefreshesWhenAnOperationStartsAndEnds( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } }, size: new( 1600, 900 ) );
        const string owner = "toolbar:share.capture-clipboard-region";
        var before = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner );

        Assert.True( Assert.IsType<WidgetVisual>( before.Payload )
            .Enabled );

        s.Command( CommandNames.CaptureClipboardRegion );
        var operation = Assert.Single( s.Effects.OfType<CaptureScreen>( ) ).Operation;

        Assert.False( Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == owner )
                .Payload )
            .Enabled );

        s.Complete( operation, OperationCompletion<OperationMessage>.Failed( "canceled" ) );
        Assert.True( Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == owner )
                .Payload )
            .Enabled );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CancelingGripRestoresBothModelPreferenceAndPaintedPosition( bool focusLost )
    {
        var s = Scenario.Start( );
        var preference = s.App.State.Toolbar;
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip );

        s
            .Press( grip.Bounds.Center.X, grip.Bounds.Center.Y )
            .Move( grip.Bounds.Center.X + 30, grip.Bounds.Center.Y + 40 );

        if ( focusLost )
        {
            s.Send( new FocusChanged( 0, false, false, false ) );
        }
        else
        {
            s.Key( TestKeys.Escape );
        }

        Assert.Equal( preference, s.App.State.Toolbar );
        Assert.Equal( grip.Bounds, s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip )
            .Bounds );

        Assert.DoesNotContain( s.Effects, effect => effect is SaveToolbar );
    }

    [Fact]
    public void HoverAfterGripTranslationDoesNotAllocateABoxPerHit( )
    {
        var s = Scenario.Start( );
        var surface = Assert.IsAssignableFrom<WidgetSurface>( s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Toolbar ) );
        var grip = surface.Layout.Find( "grip" )!.Bounds.Center;
        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 20, grip.Y + 30 )
            .Release( );

        var point = surface.Layout.Find( "width" )!.Bounds.Center;
        _ = surface.Layout.Hit( point );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var i = 0; i < 100; i++ )
        {
            Assert.NotNull( surface.Layout.Hit( point ) );
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );
    }
}
