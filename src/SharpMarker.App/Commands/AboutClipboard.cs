using System.Globalization;
using System.Text;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>Keeps a closed About window's clipboard selection alive through the overlay's writer.</summary>
internal static class AboutClipboard
{
    internal static async Task<WorkerNotice?> KeepAsync( ClipboardService clipboard, string? text, CancellationToken stop )
    {
        if ( string.IsNullOrEmpty( text ) )
        {
            return null;
        }

        var written = await clipboard
            .WriteAsync( Encoding.UTF8.GetBytes( text ), LocalNames.Text, stop )
            .ConfigureAwait( false );

        if ( written.Success )
        {
            return null;
        }

        var reason = ProcessNotices.Exit( written );

        return new AboutClipboardFailedNotice( reason );
    }
}

file static class LocalNames
{
    internal const string Text = "text";
}
