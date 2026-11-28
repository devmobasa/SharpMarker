using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ColourClipboardTests
{
    [AvaloniaTheory]
    [InlineData( "#12AB34", true )]
    [InlineData( "invalid colour", false )]
    public async Task PickerUsesTheSharedColourParserAndCommitsOnlyValidColours( string text, bool valid )
    {
        var clipboard = new ColourClipboard( );
        await clipboard.WriteAsync( text );
        using var host = new EditingTestHost( clipboard: clipboard );
        var before = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Stroke;
        host.Session.Apply( host.Session.Controller.OpenColorPicker( ) );
        var policy = host.Session.Controller.State.Operations;
        var read = policy.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
        await host.Canvas.RunClipboardEffect( new ColorClipboardRead( read.Id ) );
        host.Session.Handle( new KeyEvent( host.Session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
        var expected = valid ? new Rgba( 18, 171, 52 ) : before;
        Assert.Equal( expected, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Stroke );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ColourClipboardReadsAndWritesThroughTheHostAndRetiresBusyState( bool fail )
    {
        var clipboard = new ColourClipboard { Fail = fail };
        using var host = new EditingTestHost( clipboard: clipboard );
        var policy = host.Session.Controller.State.Operations;
        var write = policy.Admit( OperationSlot.ColorCopy, UiText.English.Operations );
        await host.Canvas.RunClipboardEffect( new ClipboardWrite( "text/plain", "#12AB34", write.Id ) );
        Assert.False( policy.IsBusy( OperationSlot.ColorCopy ) );
        Assert.Equal( fail ? null : "#12AB34", clipboard.Text );
        var read = policy.Admit( OperationSlot.ColorPaste, UiText.English.Operations );
        await host.Canvas.RunClipboardEffect( new ColorClipboardRead( read.Id ) );
        Assert.False( policy.IsBusy( OperationSlot.ColorPaste ) );
        Assert.Equal( 1, clipboard.Reads );
    }

    private sealed class ColourClipboard : IPreviewClipboard
    {
        internal string? Text { get; private set; }

        internal bool Fail { get; init; }

        internal int Reads { get; private set; }

        public Task<string?> ReadAsync( CancellationToken stop = default )
        {
            Reads++;
            if ( Fail )
            {
                throw new InvalidOperationException( "Clipboard test failure" );
            }

            return Task.FromResult( Text );
        }

        public Task WriteAsync( string text, CancellationToken stop = default )
        {
            if ( Fail )
            {
                throw new InvalidOperationException( "Clipboard test failure" );
            }

            Text = text;

            return Task.CompletedTask;
        }
    }
}
