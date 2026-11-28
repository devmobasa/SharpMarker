using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class TextClipboardTests
{
    [AvaloniaFact]
    public void CommandCopyCutAndPasteUseTheActiveTextAndLeaveCanvasHistoryAlone( )
    {
        var clipboard = new MemoryClipboard( );
        using var host = new EditingTestHost( clipboard: clipboard );
        BeginText( host, "Copy me" );
        var document = host.Session.Snapshot.Document;
        host.Key( Key.A, RawInputModifiers.Meta );
        host.Key( Key.C, RawInputModifiers.Meta );
        Assert.Equal( "Copy me", clipboard.Text );
        Assert.Equal( "Copy me", host.Session.Controller.Router.TextInput!.Text );
        host.Key( Key.X, RawInputModifiers.Meta );
        Assert.Equal( "", host.Session.Controller.Router.TextInput!.Text );
        host.Key( Key.V, RawInputModifiers.Meta );
        Assert.Equal( "Copy me", host.Session.Controller.Router.TextInput!.Text );
        Assert.Same( document, host.Session.Snapshot.Document );
        host.Key( Key.Return );
        Assert.Equal( "Copy me", Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) ).Text );
    }

    [AvaloniaFact]
    public async Task PendingPasteCannotReachAReplacedControllerOrAFinishedEditor( )
    {
        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new MemoryClipboard { PendingRead = pending.Task };
        using var host = new EditingTestHost( clipboard: clipboard );
        BeginText( host, "Old" );
        host.Key( Key.V, RawInputModifiers.Meta );
        var empty = SavedDrawings.Reread( host.Session.Snapshot );
        host.Canvas.CancelInput( );
        host.Session.Restore( empty );
        BeginText( host, "New" );
        pending.SetResult( " stale" );
        await Task.Yield( );
        EditingTestHost.Pump( );
        Assert.Equal( "New", host.Session.Controller.Router.TextInput!.Text );
        host.Key( Key.Return );
        Assert.Equal( "New", Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) ).Text );
    }

    [AvaloniaTheory]
    [InlineData( false, "The clipboard holds no text that can be pasted" )]
    [InlineData( true, "The system clipboard is busy" )]
    public void PasteLeavesSelectedTextInPlaceWhenTheClipboardIsEmptyOrBusy( bool busy, string notice )
    {
        var clipboard = new MemoryClipboard { BusyRead = busy };
        using var host = new EditingTestHost( clipboard: clipboard );
        BeginText( host, "Keep me" );
        host.Key( Key.A, RawInputModifiers.Meta );
        host.Key( Key.V, RawInputModifiers.Meta );

        Assert.Equal( "Keep me", host.Session.Controller.Router.TextInput!.Text );
        Assert.Equal( notice, host.Session.Controller.State.Notices.Text );
    }

    [AvaloniaFact]
    public void FailedCutPreservesTheSelectedTextAndRetiresItsOperation( )
    {
        var clipboard = new MemoryClipboard { FailWrite = true };
        using var host = new EditingTestHost( clipboard: clipboard );
        BeginText( host, "Keep me" );
        host.Key( Key.A, RawInputModifiers.Meta );
        host.Key( Key.X, RawInputModifiers.Meta );
        Assert.Equal( "Keep me", host.Session.Controller.Router.TextInput!.Text );
        clipboard.FailWrite = false;
        host.Key( Key.X, RawInputModifiers.Meta );
        Assert.Equal( "Keep me", clipboard.Text );
        Assert.Equal( "", host.Session.Controller.Router.TextInput!.Text );
    }

    private static void BeginText( EditingTestHost host, string text )
    {
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( text );
    }

    private sealed class MemoryClipboard : IPreviewClipboard
    {
        internal string? Text { get; private set; }

        internal Task<string?>? PendingRead { get; init; }

        internal bool FailWrite { get; set; }

        internal bool BusyRead { get; init; }

        public Task<string?> ReadAsync( CancellationToken stop = default ) => BusyRead
            ? Task.FromException<string?>( new PreviewClipboardException( WorkerNoticeId.SystemClipboardBusy ) )
            : PendingRead ?? Task.FromResult( Text );

        public Task WriteAsync( string text, CancellationToken stop = default )
        {
            if ( FailWrite )
            {
                throw new InvalidOperationException( "Clipboard test failure" );
            }

            Text = text;

            return Task.CompletedTask;
        }
    }
}
