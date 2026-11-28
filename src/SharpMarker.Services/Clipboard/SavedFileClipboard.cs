using System.Text;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Clipboard;

/// <summary>
/// Puts a saved file on the clipboard as a reference to it, which file managers and chat apps paste as the file. Making the file can take
/// minutes, so what was on the clipboard when it began is remembered, and a clipboard that changed meanwhile is left alone.
/// </summary>
public sealed class SavedFileClipboard( ClipboardService clipboard )
{
    private const string LineEnd = "\r\n";

    public Task<string?> BeforeAsync( CancellationToken stop ) => clipboard.FingerprintAsync( stop );

    public async Task<ClipboardFileResult> CopyAsync( string path, string? before, CancellationToken stop )
    {
        var now = await clipboard
            .FingerprintAsync( stop )
            .ConfigureAwait( false );

        if ( now != before )
        {
            return ClipboardFileResult.LeftAlone;
        }

        var written = await clipboard
            .WriteAsync( UriList( path ), ProtocolNames.TextUriList, stop )
            .ConfigureAwait( false );

        if ( written.Feedback is FixedWorkerNotice { Kind: WorkerNoticeId.ClipboardHelperMissing } )
        {
            return ClipboardFileResult.HelperMissing;
        }

        return written.Success ? ClipboardFileResult.Copied : ClipboardFileResult.Failed;
    }

    /// <summary>A <c>text/uri-list</c> of one file: its <c>file://</c> address, escaped, and the line end the format asks for.</summary>
    internal static byte[] UriList( string path ) => Encoding.UTF8.GetBytes( new Uri( Path.GetFullPath( path ) ).AbsoluteUri + LineEnd );
}
