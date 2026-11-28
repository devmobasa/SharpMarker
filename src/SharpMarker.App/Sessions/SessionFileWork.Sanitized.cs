using SharpMarker.Domain;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal static partial class SessionFileWork
{
    private static SessionOperationResult Sanitize( SessionFileInput input, SessionOperations operations, string destination, CancellationToken stop )
    {
        ReadOnlyMemory<byte>? Read( AssetId id )
        {
            var bytes = ReadImageBytes( input, id, stop );
            if ( bytes is null )
            {
                return null;
            }

            return bytes;
        }

        var copy = SanitizedCopyService.Prepare( input.Snapshot.Session, input.Request.Canvas, Read, stop );
        stop.ThrowIfCancellationRequested( );

        return operations.Create( destination, initial: copy.Session, newAssets: copy.Assets );
    }

    private static SessionOperationResult RecoverSnapshot( SessionFileInput input, SessionOperations operations, string destination, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        return operations.SaveAs( input.Snapshot, destination, input.Assets );
    }

    private static byte[]? ReadImageBytes( SessionFileInput input, AssetId id, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( input.Assets.TryGetValue( id, out var fresh ) )
        {
            return fresh;
        }

        if ( !input.Snapshot.RetainedAssets.TryGetValue( id, out var retained ) )
        {
            return null;
        }

        using var buffer = new MemoryStream( );
        retained.CopyTo( buffer, stop );
        stop.ThrowIfCancellationRequested( );

        return buffer.ToArray( );
    }
}
