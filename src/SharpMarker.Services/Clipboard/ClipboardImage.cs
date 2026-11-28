using System.Text;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Images;
using SharpMarker.Services.Portals;

namespace SharpMarker.Services.Clipboard;

public static class ClipboardImage
{
    public static ImageAdmission Read( ClipboardContent content, CancellationToken stop )
    {
        if ( content.Mime != ProtocolNames.TextUriList )
        {
            return ImageImporter.Admit( content.Bytes, stop );
        }

        var uris = Encoding
            .UTF8.GetString( content.Bytes )
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .Where( line => !line.StartsWith( '#' ) )
            .ToArray( );

        if ( uris.Length != 1 || !LocalFileUri.TryGetPath( uris[0], out var path, out _ ) )
        {
            return new( null, null, WorkerNoticeId.ClipboardSingleLocalImageRequired );
        }

        return ImageFileImportService.Read( path, stop );
    }
}
