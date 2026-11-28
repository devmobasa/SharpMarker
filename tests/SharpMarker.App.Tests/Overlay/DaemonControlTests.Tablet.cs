using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ApplicationAutosaveAndDeferredHideSaveUseTheRealToolDuringAHold( bool hideSave )
    {
        using var daemon = new Daemon( save: true, autosaveSeconds: 1 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var owner = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        Assert.False( owner.Dirty );
        HoldTabletEraser( daemon );
        daemon.AfterOwnerStep( );
        Assert.False( owner.Dirty );
        daemon.Controller.Execute( CommandNames.SetDrawingThickness, 20f );
        if ( hideSave )
        {
            // Exercise the deferred publication boundary while a hold still owns the live tool.
            daemon.Sessions.Hidden( activated: true );
        }

        daemon.DrainUntil( ( ) =>
        {
            daemon.AfterOwnerStep( );

            return File.Exists( owner.ActivePath ) && !owner.Dirty && !owner.Saving;
        } );

        Assert.Equal( Tool.Eraser, daemon.Controller.State.Session.Tools.CurrentTool );
        AssertStoredTool( owner.ActivePath );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ApplicationShutdownAndFailedPrimaryRecoveryUseTheRealToolDuringAHold( bool failPrimary )
    {
        using var daemon = new Daemon( save: true );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        HoldTabletEraser( daemon );
        daemon.Controller.Execute( CommandNames.SetDrawingThickness, 20f );
        var owner = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        if ( failPrimary )
        {
            Directory.CreateDirectory( owner.ActivePath );
        }

        daemon.Handle( new StopRequested( ) );
        Assert.Equal( failPrimary ? 1 : 0, daemon.RunLoop( ) );
        Assert.Equal( Tool.Eraser, daemon.Controller.State.Session.Tools.CurrentTool );
        var path = owner.ActivePath;
        if ( failPrimary )
        {
            var paths = ( AppPaths ) daemon.Field( "_paths" )!;
            path = Assert.Single( Directory.GetFiles( paths.StateDirectory, "*.recovery-*.wayscriber" ) );
        }

        AssertStoredTool( path );
    }

    private static void HoldTabletEraser( Daemon daemon )
    {
        Assert.Equal( Tool.Pen, daemon.Controller.State.Session.Tools.CurrentTool );
        daemon.Controller.Handle( new PointerButton( 0, new( 100, 200 ), MouseButton.StylusSecondary, true, Modifiers.None ) );
        Assert.Equal( Tool.Eraser, daemon.Controller.State.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ATrayChoiceThatKeepsTheBoardDoesNotDirtyTheTemporaryTool( )
    {
        using var daemon = new Daemon( save: true );
        HoldTabletEraser( daemon );
        daemon.Handle( new TrayRequested( new( CommandNames.SwitchBoard, BoardId.Overlay ) ) );
        Assert.False( (( SessionPersistence ) daemon.Field( "_persistence" )!).Dirty );
        Assert.Equal( Tool.Eraser, daemon.Controller.State.Session.Tools.CurrentTool );
    }

    private static void AssertStoredTool( string path )
    {
        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value;
        Assert.NotNull( saved );
        Assert.Equal( Tool.Pen, saved.Session.Tools.CurrentTool );
        Assert.Equal( 20, saved.Session.Tools.StyleFor( Tool.Eraser ).Width );
    }
}
