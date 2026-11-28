using System.Text;
using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class NativeReplayClipboardTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task NamedPasteboardPublishesOneFileUrlOnlyWhileUnchanged( bool changed )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "Requires the public macOS pasteboard API." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        var board = new MacImagePasteboard( "cs.wayscriber.replay-tests." + Guid.NewGuid( ) );
        var transport = new MacShapeClipboard( board );
        var stop = TestContext.Current.CancellationToken;
        var available = false;
        try
        {
            var initial = await transport.FingerprintAsync( stop );
            if ( initial is null )
            {
                Assert.Skip( "The sandbox cannot reach the macOS pasteboard server; native file-reference acceptance remains pending." );
            }

            available = true;
            Assert.True( await transport.WriteAsync( new( "text/plain", Encoding.UTF8.GetBytes( "before" ) ), stop ) );
            var before = await transport.FingerprintAsync( stop );
            Assert.NotNull( before );
            if ( changed )
            {
                Assert.True( await transport.WriteAsync( new( "text/plain", Encoding.UTF8.GetBytes( "keep" ) ), stop ) );
            }

            var path = directory.File( "Clip # ü.mp4" );
            File.WriteAllText( path, "replay" );
            var bytes = Encoding.UTF8.GetBytes( new Uri( path ).AbsoluteUri );
            var result = await transport.WriteIfUnchangedAsync( new( "public.file-url", bytes ), before, stop );

            Assert.Equal( changed ? ClipboardFileResult.LeftAlone : ClipboardFileResult.Copied, result );
            Assert.Equal( 1, board.ItemCount );
            if ( changed )
            {
                Assert.Equal( "keep", Encoding.UTF8.GetString( board.ReadRepresentation( "public.utf8-plain-text" ) ) );
            }
            else
            {
                Assert.Equal( bytes, board.ReadRepresentation( "public.file-url" ) );
            }
        }
        finally
        {
            if ( available )
            {
                board.ReleaseTemporary( );
            }
        }
    }
}
