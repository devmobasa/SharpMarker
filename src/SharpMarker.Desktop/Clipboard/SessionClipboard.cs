using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;

namespace SharpMarker.Desktop;

internal sealed class SessionClipboard
{
    private readonly PreviewSession _session;

    private readonly PreviewImageCodec _imageCodec;

    private readonly Guid _clipboardInstance = Guid.NewGuid( );

    private long _clipboardGeneration;

    private readonly IPreviewShapeClipboard _shapeTransport;

    private readonly PreviewShapeClipboard _shapesClipboard;

    private readonly IPreviewImageClipboard _imageClipboard;

    internal SessionClipboard( PreviewSession session, IPreviewShapeClipboard transport, IPreviewImageClipboard images, PreviewImageCodec codec )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( transport );
        ArgumentNullException.ThrowIfNull( images );
        ArgumentNullException.ThrowIfNull( codec );

        _session = session;
        _shapeTransport = transport;
        _imageClipboard = images;
        _imageCodec = codec;
        _shapesClipboard = new( transport, codec );
    }

    internal IPreviewShapeClipboard ShapeTransport => _shapeTransport;

    internal Task RunShapeClipboard( OperationRequest request )
    {
        if ( request is CopyShapes copy )
        {
            return CopyShapesAsync( copy );
        }

        var viewport = _session.Controller.State.Viewport;
        var scale = _session.Scale;
        var style = _session.Snapshot.Tools.StyleFor( Tool.Image );

        return _session.RunOperation( request, async stop =>
        {
            using var budget = CancellationTokenSource.CreateLinkedTokenSource( stop );
            budget.CancelAfter( TimeSpan.FromSeconds( ClipboardLimits.TimeoutSeconds ) );
            if ( request is ClipboardRead )
            {
                var read = await _shapeTransport.ReadAsync( PreviewClipboardTypes.Images, budget.Token );
                var image = await ReadClipboardImage( read, budget.Token );

                return PreviewSession.ImportedResult( image, "Clipboard image" );
            }

            var paste = ( ReadPaste ) request;
            var content = await _shapesClipboard.ReadAsync( budget.Token );
            if ( content.Shapes is { } shapes )
            {
                return OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( paste.Scene, shapes.Shapes,
                    [.. shapes.Assets.Select( asset => new PasteAsset( asset.Metadata, asset.Bytes ) )], shapes.Instance + ":" + shapes.Generation ) );
            }

            var admitted = await ReadClipboardImage( content.Image, budget.Token );

            return PreviewSession.ObjectImageResult( paste.Scene, admitted, viewport, scale, style );
        } );
    }

    private Task CopyShapesAsync( CopyShapes request )
    {
        var assets = _session.CaptureAssets( request.Snapshot );
        var generation = ++_clipboardGeneration;
        var scale = _session.Scale;
        var antialiasing = _session.Controller.Antialiasing;
        var colors = _session.Controller.ExportColors.Over( _session.Controller.State.Backdrop );

        return _session.RunOperation( request, async stop =>
        {
            using ( assets )
            {
                if ( request.AsImage )
                {
                    var png = await Task.Run( ( ) => SelectionImageExporter.Render( request.Shapes, request.Snapshot.Document.Assets,
                        id => assets.Read( id, stop ), scale, antialiasing, stop, colors ), stop );
                    await _imageClipboard.WritePngAsync( png, stop );

                    return OperationCompletion<ShapeClipboardResult>.Noted( WorkerNoticeId.SelectionImageCopied );
                }

                var content = await Task.Run( ( ) => SelectionContent( request, assets, generation, stop ), stop );
                var published = await _shapesClipboard.CopyAsync( content, stop );

                return OperationCompletion.Of<ShapeClipboardResult>( new CopiedShapes( request.Snapshot.Document.ActiveScene, request.Shapes,
                    request.Cut, published ) );
            }
        } );
    }

    private ShapeClipboardContent SelectionContent( CopyShapes request, PreviewAssetSnapshot reader, long generation, CancellationToken stop )
    {
        var kinds = KindCatalog.Create( );
        var metadata = request.Snapshot.Document.Assets;
        var ids = request.Shapes
            .SelectMany( shape => kinds.For( shape ).Inspect( shape, metadata ).Assets )
            .Distinct( );
        var assets = ImmutableArray.CreateBuilder<ClipboardAsset>( );
        foreach ( var id in ids )
        {
            var bytes = reader.Read( id, stop );
            if ( bytes is null )
            {
                throw new IOException( "An image in the selection is missing." );
            }

            assets.Add( new( metadata[id], bytes.Value ) );
        }

        return new( _clipboardInstance, generation, request.Shapes, assets.ToImmutable( ) );
    }

    private Task<ImageAdmission> ReadClipboardImage( PreviewClipboardData? data, CancellationToken stop )
    {
        return Task.Run( ( ) => _imageCodec.Run( stop, ( ) => AdmitClipboardImage( _shapeTransport, data, stop ) ), stop );
    }

    private static ImageAdmission AdmitClipboardImage( IPreviewShapeClipboard transport, PreviewClipboardData? data, CancellationToken stop )
    {
        if ( data is null )
        {
            return new( null, null, WorkerNoticeId.ClipboardPngMissing );
        }

        if ( data.Type == PreviewClipboardTypes.FileUrl )
        {
            var text = System.Text.Encoding.UTF8.GetString( data.Bytes );
            if ( !Uri.TryCreate( text, UriKind.Absolute, out var uri ) || !IsLocalFileImage( uri ) )
            {
                return new( null, null, WorkerNoticeId.ClipboardSingleLocalImageRequired );
            }

            return ImageFileImportService.Read( uri.LocalPath, stop );
        }

        var bytes = data.Bytes;
        if ( data.Type == PreviewClipboardTypes.Tiff )
        {
            bytes = transport.ConvertTiffToPng( bytes );
        }

        return ImageImporter.Admit( bytes, stop );
    }

    private static bool IsLocalFileImage( Uri uri ) => uri.IsFile && uri.IsLoopback &&
        string.IsNullOrEmpty( uri.Query ) && string.IsNullOrEmpty( uri.Fragment );

    private static class ClipboardLimits
    {
        internal const int TimeoutSeconds = 5;
    }
}
