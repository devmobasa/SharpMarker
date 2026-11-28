using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ExportCancellationTests
{
    [AvaloniaFact]
    public async Task CanceledQueuedNativeWriteDoesNotPublish( )
    {
        using var stop = new CancellationTokenSource( );
        using var queued = new ManualResetEventSlim( );
        var publications = 0;
        var clipboard = new MacImageClipboard( _ => publications++ );
        var worker = Task.Run( ( ) =>
        {
            var pending = clipboard.WritePngAsync( CanvasExportTests.Png( ), stop.Token );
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
        using var session = new PreviewSession( launcher: launcher );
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
    public async Task OpenFolderIsCanceledAtDisposal( )
    {
        var launcher = new PendingLauncher( );
        using var session = new PreviewSession( launcher: launcher );
        session.Apply( Outcome.With( new OpenFolder( "/tmp/example.png" ) ) );
        await launcher.Started.Task;
        session.Dispose( );
        Assert.True( launcher.Token.IsCancellationRequested );
        launcher.Finished.SetCanceled( );
    }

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
