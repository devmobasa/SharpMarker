using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DebugInfoLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task LateClipboardCompletionCannotReportIntoAReplacedOrDisposedSession( bool dispose )
    {
        var clipboard = new PendingClipboard( );
        using var host = new EditingTestHost( clipboard: clipboard );
        host.Session.Execute( CommandNames.CopyDebugInfo );
        var work = host.Session.DebugInfoWork;

        if ( dispose )
        {
            host.Session.Dispose( );
        }
        else
        {
            host.Session.Restore( host.Session.Snapshot );
        }

        var notice = host.Session.Controller.State.Notices.Text;
        clipboard.Complete( );
        await work;

        Assert.Equal( 1, clipboard.Writes );
        Assert.Equal( notice, host.Session.Controller.State.Notices.Text );
    }

    [AvaloniaFact]
    public async Task AHiddenCanvasCanFinishDebugCopyWithoutResumingOrChangingItsDrawing( )
    {
        var clipboard = new PendingClipboard( );
        using var host = new EditingTestHost( clipboard: clipboard );
        host.Session.AddTestScene( );
        var snapshot = host.Session.Snapshot;
        host.Session.Execute( CommandNames.CopyDebugInfo );

        host.Canvas.Pause( );
        host.Window.Hide( );
        clipboard.Complete( );
        await host.Session.DebugInfoWork;

        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoCopied, host.Session.Notice );
        Assert.False( host.Window.IsVisible );
        Assert.False( host.Canvas.HasDeadline );
        Assert.Same( snapshot, host.Session.Snapshot );
    }

    [AvaloniaFact]
    public async Task ClipboardTimeoutReleasesTheDebugCopyGuardAndAllowsRetry( )
    {
        var time = new ReadinessTestTime( );
        var clipboard = new PendingClipboard( );
        using var host = new EditingTestHost( clipboard: clipboard, time: time );
        host.Session.Execute( CommandNames.CopyDebugInfo );

        time.Advance( ClipboardTimeoutMilliseconds );
        await host.Session.DebugInfoWork;
        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoNotCopied, host.Session.Notice );

        clipboard.Complete( );
        host.Session.Execute( CommandNames.CopyDebugInfo );
        await host.Session.DebugInfoWork;
        Assert.Equal( 2, clipboard.Writes );
        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoCopied, host.Session.Notice );
    }

    [AvaloniaFact]
    public async Task PanelDiagnosticsDescribeTheSelectedDisplayAndHiddenModeWithoutReadingProfileContents( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        panel.RefreshDisplays( );
        var report = "";
        session.DebugTextRequested = ( text, _ ) =>
        {
            report = text;

            return Task.CompletedTask;
        };

        session.Execute( CommandNames.CopyDebugInfo );
        await session.DebugInfoWork;

        Assert.Contains( "Mode: Hidden", report, StringComparison.Ordinal );
        Assert.Contains( $"Selected display: {panel.SelectedDisplay!.Id};", report, StringComparison.Ordinal );
        Assert.Contains( "backing scale 1", report, StringComparison.Ordinal );
        Assert.Contains( "window render scale:", report, StringComparison.Ordinal );
        Assert.Contains( "unknown (no native frame observed)", report, StringComparison.Ordinal );
        Assert.DoesNotContain( directory.Root, report, StringComparison.Ordinal );
        Assert.Equal( session.Controller.UiText.AppNotices.DebugInfoCopied, panel.DisplayStatus );
        Assert.False( panel.IsInkVisible );
        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }

    [Fact]
    public async Task NoClipboardAdapterReportsFailureWithoutThrowing( )
    {
        using var session = new PreviewSession( );

        session.Execute( CommandNames.CopyDebugInfo );
        await session.DebugInfoWork;

        Assert.Equal( session.Controller.UiText.AppNotices.DebugInfoNotCopied, session.Notice );
    }

    private sealed class PendingClipboard : IPreviewClipboard
    {
        private readonly TaskCompletionSource _completion = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal int Writes { get; private set; }

        internal void Complete( ) => _completion.TrySetResult( );

        public Task<string?> ReadAsync( CancellationToken stop = default )
        {
            throw new InvalidOperationException( "A report only writes the clipboard." );
        }

        public Task WriteAsync( string text, CancellationToken stop = default )
        {
            Writes++;

            return _completion.Task;
        }
    }

    private const int ClipboardTimeoutMilliseconds = 5000;
}
