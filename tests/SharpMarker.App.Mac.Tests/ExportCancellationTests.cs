using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Mac.Tests;

public sealed class ExportCancellationTests
{
    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English, "The folder could not be opened" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "无法打开文件夹" )]
    public async Task DeletedFileFromReopenedNoticeKeepsOverlayVisibleWithoutLaunching( string language, string feedback )
    {
        using var files = new ExportTestDirectory( );
        var file = Path.Combine( files.Path, "Saved.png" );
        File.WriteAllBytes( file, TestImages.Png( ) );
        var time = new ManualTimeProvider( );
        var launcher = new PendingLauncher( );

        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = time,
            Launcher = launcher,
            ReadEnvironment = name => name == UiLanguageNames.Override ? language : null
        } );

        using var host = new EditingTestHost( session: session );
        session.HideRequested += host.Window.Hide;

        var save = Assert.Single( session.Controller.Execute( CommandNames.SaveCanvasPng ).Effects.OfType<ExportCanvas>( ) );
        session.Handle( new Completed( session.Now, save.Operation, OperationCompletion.Of( new OperationMessage( "Saved screenshot", SavedPath: file ) ) ) );
        time.Advance( TimeSpan.FromSeconds( 9 ) );
        session.Handle( new Tick( session.Now ) );
        Assert.False( session.Controller.NoticeToastShown );
        session.Execute( CommandNames.ShowLastNotice );
        var open = Assert.Single( session.Controller.Build( ), node => node.Key.Owner == "saved:open" ).Bounds.Center;
        File.Delete( file );

        host.ClickAt( new( open.X, open.Y ) );

        await PreviewTestDispatcher.WaitUntilAsync( ( ) => session.Controller.State.Notices.Text == feedback, "the missing-file notice" );

        Assert.True( host.Window.IsVisible );
        Assert.False( launcher.Started.Task.IsCompleted );
        Assert.Equal( feedback, session.Controller.State.Notices.Text );
    }

    [AvaloniaFact]
    public async Task CanceledQueuedNativeWriteDoesNotPublish( )
    {
        using var stop = new CancellationTokenSource( );
        using var queued = new ManualResetEventSlim( );
        var publications = 0;
        var clipboard = new MacImageClipboard( _ => publications++ );
        var worker = Task.Run( ( ) =>
        {
            var pending = clipboard.WritePngAsync( TestImages.Png( ), stop.Token );
            queued.Set( );

            return pending;
        } );
        Assert.True( queued.Wait( TimeSpan.FromSeconds( 5 ) ) );
        stop.Cancel( );
        EditingTestHost.Pump( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => worker );
        Assert.Equal( 0, publications );
    }

    [AvaloniaFact]
    public async Task ControllerReplacementCancelsLinkAndRejectsItsLateFailure( )
    {
        var launcher = new PendingLauncher( );
        using var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher } );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.TrayLink, UiText.English.Operations );
        var delivery = session.RunLaunchEffect( new LaunchTrayLink( admission.Id, "open_release_page", "https://example.com" ) );
        await launcher.Started.Task;
        session.Restore( session.Snapshot );
        var replacement = session.Controller;
        var notice = replacement.State.Notices.Text;
        Assert.True( launcher.Token.IsCancellationRequested );
        launcher.Finished.SetException( new IOException( "Late launch failure" ) );
        await delivery;
        Assert.Equal( notice, replacement.State.Notices.Text );
    }

    [AvaloniaFact]
    public async Task OpenFolderHidesBeforeLaunchCompletesAndCancelsAtDisposal( )
    {
        using var files = new ExportTestDirectory( );
        var file = Path.Combine( files.Path, "Saved.png" );
        File.WriteAllBytes( file, TestImages.Png( ) );
        var launcher = new PendingLauncher( );
        using var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher } );
        using var host = new EditingTestHost( session: session );
        session.HideRequested += host.Window.Hide;

        session.Apply( Outcome.With( new OpenFolder( file ) ) );

        await launcher.Started.Task.WaitAsync( TimeSpan.FromSeconds( 5 ) );
        Assert.False( host.Window.IsVisible );
        session.Dispose( );
        Assert.True( launcher.Token.IsCancellationRequested );
        launcher.Finished.SetCanceled( );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    public async Task HeldFolderCheckLeavesUiResponsiveAndCannotAffectAReopenedOverlay( bool exists )
    {
        var timeout = TimeSpan.FromSeconds( CheckTimeoutSeconds );
        var checking = new TaskCompletionSource<int>( TaskCreationOptions.RunContinuationsAsynchronously );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var launcher = new PendingLauncher( );
        launcher.Finished.SetResult( );
        using var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher } );
        var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        using var closing = PanelTestFactory.Closing( panel );
        session.Links.FileExists = Exists;
        panel.PassThrough( );
        Assert.True( panel.IsInkVisible );

        var owner = Environment.CurrentManagedThreadId;
        var work = session.Links.OpenSavedFolderAsync( Path.Combine( Path.GetTempPath( ), "Saved.png" ) );
        string? notice;
        try
        {
            Assert.NotEqual( owner, await checking.Task.WaitAsync( timeout ) );
            Assert.False( work.IsCompleted );
            panel.HideOverlay( );
            Assert.False( panel.IsInkVisible );
            panel.PassThrough( );
            Assert.True( panel.IsInkVisible );
            notice = session.Controller.State.Notices.Text;
        }
        finally
        {
            release.SetResult( );
        }

        await work.WaitAsync( timeout );
        Assert.True( panel.IsInkVisible );
        Assert.Equal( notice, session.Controller.State.Notices.Text );
        Assert.False( launcher.Started.Task.IsCompleted );

        bool Exists( string _ )
        {
            checking.SetResult( Environment.CurrentManagedThreadId );
            release.Task.WaitAsync( timeout ).GetAwaiter( ).GetResult( );

            return exists;
        }
    }

    private const int CheckTimeoutSeconds = 5;

    private sealed class PendingLauncher : IPreviewLauncher
    {
        internal TaskCompletionSource Started { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal TaskCompletionSource Finished { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal CancellationToken Token { get; private set; }

        public Task OpenAsync( string target, PreviewOpenKind kind, CancellationToken stop )
        {
            Token = stop;
            Started.SetResult( );

            return Finished.Task;
        }
    }
}
