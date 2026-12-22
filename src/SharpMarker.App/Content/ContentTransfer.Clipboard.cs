using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Clipboard;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.App;

internal sealed partial class ContentTransfer
{
    private readonly Guid _clipboardInstance = Guid.NewGuid( );

    private long _clipboardGeneration;

    private ShapeClipboardChannel? _shapeClipboard;

    private readonly object _shapeClipboardGate = new( );

    private ShapeClipboardChannel ShapesClipboard
    {
        get
        {
            lock ( _shapeClipboardGate )
            {
                return _shapeClipboard ??= new( _clipboard, ( bytes, stop ) => _imageDecodeSlot.Run( stop, ( ) => ShapeClipboardCodec.Decode( bytes, stop ) ),
                    ( content, stop ) => _imageDecodeSlot.Run( stop, ( ) => ShapeClipboardCodec.Encode( content, stop ) ) );
            }
        }
    }

    private bool ClipboardEffect( Effect effect )
    {
        if ( effect is CopyMarkdown markdown )
        {
            CopyAsMarkdown( markdown );

            return true;
        }

        if ( effect is ReadTextClipboard text )
        {
            _workers.Start( text, async stop =>
            {
                var read = await _clipboard
                    .ReadTextAsync( stop )
                    .ConfigureAwait( false );

                return read.Success
                    ? new TextPaste( text.Generation, text.Revision, read.Text )
                    : new OperationFailure( read.Feedback ?? new FixedWorkerNotice( WorkerNoticeId.ClipboardTextMissing ) );
            } );

            return true;
        }

        if ( effect is CopyShapes copy )
        {
            CopyShapeSelection( copy );

            return true;
        }

        if ( effect is ReadPaste paste )
        {
            ReadShapePaste( paste );

            return true;
        }

        if ( effect is ClipboardWrite write )
        {
            CopyColor( write );

            return true;
        }

        if ( effect is TextClipboardWrite textCopy )
        {
            CopyText( textCopy );

            return true;
        }

        if ( effect is ClipboardRead read )
        {
            ReadImageClipboard( read );

            return true;
        }

        if ( effect is ColorClipboardRead color )
        {
            ReadColor( color );

            return true;
        }

        return false;
    }

    private void CopyShapeSelection( CopyShapes request )
    {
        var owned = _persistence.RetainSnapshot( request.Snapshot );
        var pending = _persistence.PendingAssets;
        var generation = ++_clipboardGeneration;
        var scale = Overlay?.RasterScale ?? 1;
        var antialiasing = _host.Config.Performance.EnableAntialiasing;

        // The picture has no board, but its ink and text halos show as they do on the board it was copied from, or over the frozen desktop.
        // The page's redactions go along, as a selection can leave out one that hides part of the board under a text.
        var redactions = RedactionStack.Of( request.Snapshot.Document.Active.Shapes );
        var colors = _controller.ExportColors.Over( _controller.State.Backdrop, redactions );
        var frozen = _hooks.Frozen( );
        _workers.Start( request, async stop =>
        {
            var reader = SnapshotAssets.Reader( owned, frozen, pending, stop );
            var kinds = KindCatalog.Create( );
            var metadata = request.Snapshot.Document.Assets;
            var assets = request
                .Shapes.SelectMany( shape => kinds
                    .For( shape )
                    .Inspect( shape, metadata )
                    .Assets )
                .Distinct( )
                .Select( id => new ClipboardAsset( metadata[id], reader( id ) ?? throw new IOException( "An image in the selection is missing" ) ) )
                .ToImmutableArray( );

            if ( request.AsImage )
            {
                return await CopySelectionImage( request, reader, scale, antialiasing, colors, stop )
                    .ConfigureAwait( false );
            }

            var content = new ShapeClipboardContent( _clipboardInstance, generation, request.Shapes, assets );
            var published = await ShapesClipboard
                .CopyDetailedAsync( content, stop )
                .ConfigureAwait( false );

            return new CopiedShapes( request.Snapshot.Document.ActiveScene, request.Shapes, request.Cut, published.Success ) { Feedback = published.Feedback };
        }, owned );
    }

    private async Task<OperationCompletion<ShapeClipboardResult>> CopySelectionImage( CopyShapes request, Func<AssetId, ReadOnlyMemory<byte>?> reader,
        float scale, bool antialiasing, InkColors colors, CancellationToken stop )
    {
        var png = SharpMarker.Services.Capture.SelectionImageExporter.Render( request.Shapes, request.Snapshot.Document.Assets, reader, scale, antialiasing,
            stop, colors );

        stop.ThrowIfCancellationRequested( );
        var copied = await _clipboard
            .WriteAsync( png, LocalNames.ImagePng, stop )
            .ConfigureAwait( false );

        return copied.Success
            ? OperationCompletion<ShapeClipboardResult>.Noted( WorkerNoticeId.SelectionImageCopied )
            : new OperationFailure( copied.Feedback ?? new FixedWorkerNotice( WorkerNoticeId.SelectionCopyFailed ) );
    }

    private void ReadShapePaste( ReadPaste request )
    {
        var viewport = _controller.State.Viewport;
        var scale = Overlay?.RasterScale ?? 1;
        var style = _controller.State.Session.Tools.StyleFor( Tool.Image );
        _workers.Start( request, async stop =>
        {
            var read = await ShapesClipboard
                .ReadAsync( stop, request.AsNotes )
                .ConfigureAwait( false );

            if ( read.Shapes is { } shapes )
            {
                return new PastedShapes( request.Scene, shapes.Shapes, [.. shapes.Assets.Select( asset => new PasteAsset( asset.Metadata, asset.Bytes ) )],
                    shapes.Instance + ":" + shapes.Generation );
            }

            if ( read.Other is not { } other )
            {
                return new OperationFailure( read.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ClipboardPasteUnavailable ) );
            }

            if ( other.Mime is DomainTokens.ProtocolNames.TextPlainUtf8 or DomainTokens.ProtocolNames.TextPlain )
            {
                return ClipboardCanvasText.Decode( request.Scene, other.Bytes, request.AsNotes );
            }

            var image = _imageDecodeSlot.Run( stop, ( ) => ClipboardImage.Read( other, stop ) );

            return ObjectImageResult( request.Scene, image, viewport, scale, style );
        } );
    }

    private static OperationCompletion<ShapeClipboardResult> ObjectImageResult( SceneId scene, SharpMarker.Services.Images.ImageAdmission image,
        Viewport viewport, float scale, Style style, PasteOrigin origin = PasteOrigin.Clipboard, ObjectPlacement placement = ObjectPlacement.Pointer )
    {
        if ( image.Asset is not { } asset || image.Png is not { } bytes )
        {
            return new OperationFailure( image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ImageInsertFailed ) );
        }

        var width = asset.Width / scale;
        var height = asset.Height / scale;
        var fit = Math.Min( 1, Math.Min( viewport.Size.Width * 0.9f / width, viewport.Size.Height * 0.9f / height ) / viewport.Zoom );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Size = new( width * fit, height * fit ),
            Placement = default,
            Style = style
        };

        var label = origin == PasteOrigin.ImageFile ? "Insert image" : "Paste";

        return new PastedShapes( scene, [shape], [new( asset, bytes )], asset.Id.Sha256Hex, label, placement, origin );
    }
}

file static class LocalNames
{
    internal const string ImagePng = "image/png";
}
