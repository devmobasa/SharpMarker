using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SmallHostEffectTests
{
    [Fact]
    public void OnlyNewlyMergedFeaturesAwaitMacHandlers( )
    {
        var pending = PreviewEffectExecutor.Coverage
            .Where( entry => entry.Value.Handler == MacEffectHandler.Pending )
            .Select( entry => entry.Key )
            .OrderBy( type => type.FullName );

        var expected = new[] { typeof( CopyMarkdown ), typeof( SaveBoardMarkdown ), typeof( SetupBackgroundMode ) };

        Assert.Equal( expected.OrderBy( type => type.FullName ), pending );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void FocusOutputIsAnExplicitSingleCanvasNoOp( bool next )
    {
        using var session = new PreviewSession( );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        var toolbar = session.Controller.State.Toolbar;
        var notice = session.Controller.State.Notices.Text;
        var failures = 0;
        session.FeatureUnavailable += _ => failures++;

        session.Apply( Outcome.With( new FocusOutput( next ) ) );

        Assert.Equal( 0, failures );
        Assert.Same( snapshot, session.Snapshot );
        Assert.Equal( toolbar, session.Controller.State.Toolbar );
        Assert.Equal( notice, session.Controller.State.Notices.Text );
    }

    [Fact]
    public void ManualUpdateCheckExplainsThePreviewLimitationWithoutAnActivity( )
    {
        using var session = new PreviewSession( );
        var snapshot = session.Snapshot;

        session.Execute( CommandNames.CheckUpdates );

        Assert.Contains( "Update checks are unavailable", session.Notice, StringComparison.Ordinal );
        Assert.Contains( PreviewBuild.BuildName, session.Notice, StringComparison.Ordinal );
        Assert.Equal( 0, session.Controller.State.Operations.History.Count );
        Assert.Same( snapshot, session.Snapshot );
    }

    [AvaloniaFact]
    public void CopyDebugInfoUsesTheTextClipboardAndPreviewDiagnosticsWithoutChangingTheDrawing( )
    {
        var clipboard = new DebugClipboard( );
        using var host = new EditingTestHost( clipboard: clipboard );
        host.Session.AddTestScene( );
        var snapshot = host.Session.Snapshot;

        host.Session.Execute( CommandNames.CopyDebugInfo );

        Assert.Equal( 1, clipboard.Writes );
        Assert.Contains( "Wayscriber", clipboard.Text, StringComparison.Ordinal );
        Assert.Contains( "Avalonia", clipboard.Text, StringComparison.Ordinal );
        Assert.Contains( "Rendering backend:", clipboard.Text, StringComparison.Ordinal );
        Assert.Contains( "Render scale:", clipboard.Text, StringComparison.Ordinal );
        Assert.DoesNotContain( "wayland", clipboard.Text, StringComparison.OrdinalIgnoreCase );
        Assert.DoesNotContain( "recovery.json", clipboard.Text, StringComparison.Ordinal );
        Assert.Same( snapshot.Document, host.Session.Snapshot.Document );
        Assert.Same( snapshot.Histories, host.Session.Snapshot.Histories );
        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoCopied, host.Session.Notice );
    }

    [AvaloniaFact]
    public void DebugClipboardFailureReportsFailureAndAllowsRetry( )
    {
        var clipboard = new DebugClipboard { Fails = true };
        using var host = new EditingTestHost( clipboard: clipboard );

        host.Session.Execute( CommandNames.CopyDebugInfo );

        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoNotCopied, host.Session.Notice );

        clipboard.Fails = false;
        host.Session.Execute( CommandNames.CopyDebugInfo );

        Assert.Equal( 2, clipboard.Writes );
        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoCopied, host.Session.Notice );
    }

    [AvaloniaFact]
    public void ASecondDebugCopyReportsBusyWithoutStartingAnotherClipboardWrite( )
    {
        var pending = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new DebugClipboard { Pending = pending.Task };
        using var host = new EditingTestHost( clipboard: clipboard );

        host.Session.Execute( CommandNames.CopyDebugInfo );
        host.Session.Execute( CommandNames.CopyDebugInfo );

        Assert.Equal( 1, clipboard.Writes );
        Assert.Equal( host.Session.Controller.UiText.AppNotices.DebugInfoAlreadyCollecting, host.Session.Notice );
        pending.SetResult( );
    }

    private sealed class DebugClipboard : IPreviewClipboard
    {
        internal int Writes { get; private set; }

        internal string Text { get; private set; } = "";

        internal bool Fails { get; set; }

        internal Task? Pending { get; init; }

        public Task<string?> ReadAsync( CancellationToken stop = default )
        {
            throw new InvalidOperationException( "Debug copying never reads the clipboard." );
        }

        public Task WriteAsync( string text, CancellationToken stop = default )
        {
            Writes++;
            if ( Fails )
            {
                throw new IOException( "Clipboard refused the report." );
            }

            Text = text;

            return Pending ?? Task.CompletedTask;
        }
    }
}
