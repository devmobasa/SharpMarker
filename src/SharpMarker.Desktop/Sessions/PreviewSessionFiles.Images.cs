using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewSessionFiles
{
    internal Func<CancellationToken, OperationCompletion> PrepareImageReload( LoadImage request, Session snapshot,
        SessionStorePolicy? policy = null, string? sourcePath = null, bool sourceOwned = false )
    {
        var scene = snapshot.Document.Active;
        var id = request.Asset ?? (scene.Background as ImageBackground)?.Asset;
        var metadata = id is { } asset ? snapshot.Document.Assets.GetValueOrDefault( asset ) : null;
        var path = sourcePath ?? ActivePath;
        var owned = (sourceOwned || _ownership is not null) && SessionStore.PathComparer.Equals( path, ActivePath ) ||
                    _defaultOwnership is not null && IsDefault( path );

        return stop =>
        {
            if ( scene.Id != request.Scene || metadata is null || metadata.Bytes > PreviewImageLimits.MaximumEncodedBytes )
            {
                return request.Fail( WorkerNoticeId.PageImageUnavailable );
            }

            stop.ThrowIfCancellationRequested( );
            using var lease = owned ? null : SessionStore.TryAcquireOwnership( path );
            if ( !owned && lease is null )
            {
                return request.Fail( WorkerNoticeId.OriginalSessionBusy );
            }

            using var store = new SessionStore( path, policy: policy );
            var loaded = store.Load( allowMissingImages: true );
            using var stored = loaded.Value;
            if ( stored is null || !stored.RetainedAssets.TryGetValue( metadata.Id, out var retained ) )
            {
                return request.Fail( WorkerNoticeId.OriginalImageMissing );
            }

            using var buffer = new MemoryStream( );
            retained.CopyTo( buffer, stop );
            var bytes = buffer.ToArray( );
            var admitted = ImageImporter.Admit( bytes, stop );
            if ( admitted.Asset?.Width != metadata.Width || admitted.Asset.Height != metadata.Height )
            {
                return request.Fail( WorkerNoticeId.RestoredImageMismatch );
            }

            var result = new ImportedImage( metadata, bytes, scene.Name, scene.Id, request.Asset is not null )
            {
                AnySessionReference = request.AnySessionReference
            };

            return OperationCompletion.Of( result );
        };
    }
}
