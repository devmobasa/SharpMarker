using Avalonia.Headless.XUnit;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed class RecoveryShutdownTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CloseDoesNotReplayAnObservedStartupOutcome( bool cancelled )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        PanelTestFactory.RecoveryOf( panel ).OpeningStore = ( ) => FailAttempt( cancelled );

        var startup = panel.InitializeRecoveryAsync( );
        await AssertFailedAttemptAsync( startup, cancelled );

        await panel.CloseRecoveryAsync( );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task BusyStartupRefusesImmediatelyWithoutBackgroundRetry( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var time = new ReadinessTestTime( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session,
            settingsPath: directory.File( "settings.json" ), readinessTime: time );
        var recovery = PanelTestFactory.RecoveryOf( panel );
        recovery.OpeningStore = ( ) => Task.FromException( new PreviewNoticeException( static text => text.HostRecovery.DefaultSessionOwned ) );

        await panel.InitializeRecoveryAsync( );

        Assert.Equal( RecoveryStart.Finished, recovery.Start );
        Assert.Equal( 0, time.ActiveTimers );
        Assert.Equal( session.Controller.UiText.HostRecovery.DefaultSessionOwned, (( IPreviewRecoveryHost ) panel).RecoveryStatus );

        await panel.CloseRecoveryAsync( );
        panel.Dispose( );
        panel.Close( );
    }

    [AvaloniaFact]
    public async Task CloseReleasesDefaultOwnership( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        var files = (( IPreviewRecoveryHost ) panel).SessionFiles;
        var path = files.Paths.DefaultSession;
        files.SetDefaultPath( path );
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        using var ownership = SessionStore.TryAcquireOwnership( path );
        Assert.NotNull( ownership );
        files.AdoptDefaultOwnership( ownership );

        Assert.Equal( path, files.HeldDefaultPath );

        await panel.CloseRecoveryAsync( );

        Assert.Null( files.HeldDefaultPath );
        using var released = SessionStore.TryAcquireOwnership( path );
        Assert.NotNull( released );

        panel.Dispose( );
        panel.Close( );
    }

    private static Task FailAttempt( bool cancelled )
    {
        if ( cancelled )
        {
            return Task.FromCanceled( new CancellationToken( canceled: true ) );
        }

        return Task.FromException( new NotSupportedException( "The recovery attempt failed." ) );
    }

    private static async Task AssertFailedAttemptAsync( Task attempt, bool cancelled )
    {
        if ( cancelled )
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => attempt );

            return;
        }

        await Assert.ThrowsAsync<NotSupportedException>( ( ) => attempt );
    }
}
