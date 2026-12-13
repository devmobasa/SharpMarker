using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SessionCompletionTests
{
    private const string DestinationName = "Other";

    public enum FollowUp
    {
        IdleSave,
        Quit,
        SaveSession
    }

    [AvaloniaTheory]
    [InlineData( SessionFileAction.Clear, FollowUp.IdleSave, false )]
    [InlineData( SessionFileAction.Clear, FollowUp.IdleSave, true )]
    [InlineData( SessionFileAction.Clear, FollowUp.Quit, true )]
    [InlineData( SessionFileAction.Clear, FollowUp.SaveSession, true )]
    [InlineData( SessionFileAction.SaveAs, FollowUp.IdleSave, true )]
    [InlineData( SessionFileAction.SaveAs, FollowUp.Quit, true )]
    [InlineData( SessionFileAction.SaveAs, FollowUp.SaveSession, true )]
    [InlineData( SessionFileAction.Rename, FollowUp.IdleSave, true )]
    [InlineData( SessionFileAction.Rename, FollowUp.Quit, true )]
    [InlineData( SessionFileAction.Rename, FollowUp.SaveSession, true )]
    public async Task OverlappingSaveUsesTheCompletedSessionsResult( SessionFileAction action, FollowUp next, bool dirty )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var settings = directory.File( "settings.json" );
        var original = directory.File( "Original.wayscriber" );
        var destination = action == SessionFileAction.Clear ? original : OtherPath( directory );
        var shapes = action == SessionFileAction.Clear ? 0 : 2;

        var decision = action == SessionFileAction.Clear ? UnsavedDecision.Discard : UnsavedDecision.Save;
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = original, Decision = decision };
        var quit = false;
        byte[] before;

        using ( var session = new PreviewSession( ) )
        {
            using var panel = PanelTestFactory.Create( true, ( ) => quit = true, session, dialogs, settings, windowedSample: false );
            await panel.InitializeRecoveryAsync( );
            session.AddTestScene( );
            await panel.SaveDrawingAsync( );
            Assert.False( session.HasChanges );
            before = File.ReadAllBytes( original );
            if ( dirty )
            {
                session.SetPassthrough( false );
                session.AddTestScene( );
                Assert.True( session.HasChanges );
            }

            await QueueDuringWrite( panel, session, action, next, destination );

            Assert.Equal( next == FollowUp.Quit, quit );
            if ( !quit )
            {
                SessionActionTests.AssertActiveDrawing( panel, session, destination, shapes );
                await panel.FlushRecoveryAsync( );
                await panel.CloseRecoveryAsync( );
            }
        }

        if ( action == SessionFileAction.SaveAs )
        {
            Assert.Equal( before, File.ReadAllBytes( original ) );
        }
        else if ( action == SessionFileAction.Rename )
        {
            Assert.False( File.Exists( original ) );
        }

        Assert.Empty( Directory.GetFiles( directory.Root, "* (conflict *.wayscriber", SearchOption.AllDirectories ) );

        using var reopened = new PreviewSession( );
        using var restart = PanelTestFactory.Create( true, ( ) => { }, reopened, settingsPath: settings, windowedSample: false );
        await restart.InitializeRecoveryAsync( );

        SessionActionTests.AssertActiveDrawing( restart, reopened, destination, shapes );
        await restart.CloseRecoveryAsync( );
    }

    private static Task QueueDuringWrite( PreviewPanel panel, PreviewSession session, SessionFileAction action, FollowUp next, string destination )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( destination )! );
        using var lease = NativeFiles.TryLock( destination + PathNames.Lock );
        Assert.NotNull( lease );

        IPreviewRecoveryHost host = panel;
        var name = action == SessionFileAction.Clear ? null : DestinationName;
        var request = SessionActionTests.Request( session, panel, action, name );
        var operation = panel.SessionWork;
        Assert.True( host.Busy );
        Assert.False( operation.IsCompleted );

        var queued = next switch
        {
            FollowUp.IdleSave => host.RunWhenIdleAsync( ( ) => panel.SaveDrawingAsync( ) ),
            FollowUp.Quit => panel.RequestQuitAsync( ),
            _ => SessionActionTests.SaveAsync( panel, session, saveSession: true )
        };

        return Task.WhenAll( request, operation, queued );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task RefusedSaveAsReleasesTheWriterAndBusyState( bool occupied )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var original = directory.File( "Original.wayscriber" );
        var settings = directory.File( "settings.json" );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = original };
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, settings, windowedSample: false );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        await panel.SaveDrawingAsync( );
        session.SetPassthrough( false );
        session.AddTestScene( );

        // A bad name fails before a transfer exists. An occupied file returns a refused transfer.
        if ( occupied )
        {
            Directory.CreateDirectory( directory.File( "sessions" ) );
            File.Copy( original, OtherPath( directory ) );
        }

        await SessionActionTests.Request( session, panel, SessionFileAction.SaveAs, occupied ? DestinationName : "bad/name" );

        IPreviewRecoveryHost host = panel;
        Assert.False( host.Busy );
        Assert.True( session.HasChanges );
        Assert.Equal( original, host.SessionFiles.ActivePath );

        await panel.SaveDrawingAsync( );

        SessionActionTests.AssertActiveDrawing( panel, session, original, 2 );
        await panel.CloseRecoveryAsync( );
    }

    private static string OtherPath( PreviewTemporaryDirectory directory ) =>
        directory.File( Path.Combine( "sessions", $"{DestinationName}.wayscriber" ) );
}
