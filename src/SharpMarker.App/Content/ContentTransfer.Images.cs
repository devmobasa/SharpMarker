using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Images;

namespace SharpMarker.App;

internal sealed partial class ContentTransfer
{
    /// <summary>How long reading and admitting an image file may take, on the owner's clock.</summary>
    private static readonly TimeSpan ImageFileBudget = TimeSpan.FromSeconds( 10 );

    private bool ImageEffect( Effect effect )
    {
        switch ( effect )
        {
            case DecodeObjectImage decode:
                _imageDecodes.StartObject( decode );

                return true;
            case InstallObjectPixels pixels:
                _imageDecodes.InstallObject( pixels );

                return true;
            case OpenFileDialog dialog:
                ImportFile( dialog );

                return true;
            case InsertImageFile insert:
                InsertImage( insert );

                return true;
            case DecodeBackgroundImage decode:
                _imageDecodes.StartBackground( decode, _hooks.Frozen( ) );

                return true;
            case InstallBackgroundPixels decoded:
                _imageDecodes.InstallBackground( decoded );

                return true;
            case InstallImageAsset image:
                _persistence.InstallAsset( image.Asset, image.Png );
                _controller.ImageRestored( image.Asset );
                _imageDecodes.AssetInstalled( image.Asset );
                Overlay?.RefreshAssets( image.Asset );

                return true;
            case LoadImage image:
                RetryImage( image );

                return true;
            default:
                return false;
        }
    }

    private void RetryImage( LoadImage request )
    {
        var scene = _controller.State.Scene;
        var assetId = request.Asset ?? (scene.Background as ImageBackground)?.Asset;
        if ( scene.Id != request.Scene ||
             assetId is null ||
             !_controller.State.Session.Document.Assets.TryGetValue( assetId.Value, out var metadata ) ||
             metadata.Bytes > 32 * 1024 * 1024 )
        {
            _completions.Post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.PageImageUnavailable ) ) );

            return;
        }

        var path = _persistence.ActivePath;
        var ownedPath = _persistence.OwnedPath;
        var policy = SharpMarker.Services.Persistence.SessionStorePolicy.From( _host.Config );
        _workers.Start( request, stop =>
        {
            stop.ThrowIfCancellationRequested( );
            using var reservations = new SessionReservations( ownedPath );
            if ( !reservations.Reserve( path ) )
            {
                return new OperationFailure( WorkerNoticeId.OriginalSessionBusy );
            }

            using var store = new SharpMarker.Services.Persistence.SessionStore( path, policy: policy );
            var loaded = store.Load( allowMissingImages: true );
            using var snapshot = loaded.Value;
            if ( snapshot is null || !snapshot.RetainedAssets.TryGetValue( metadata.Id, out var asset ) )
            {
                return new OperationFailure( WorkerNoticeId.OriginalImageMissing );
            }

            using var pixels = new MemoryStream( );
            asset.CopyTo( pixels );
            var bytes = pixels.ToArray( );
            var admitted = _imageDecodeSlot.Run( stop, ( ) => ImageImporter.Admit( bytes, stop ) );
            if ( admitted.Asset?.Width != metadata.Width || admitted.Asset.Height != metadata.Height )
            {
                return new OperationFailure( WorkerNoticeId.RestoredImageMismatch );
            }

            var result = new ImportedImage( metadata, bytes, scene.Name, scene.Id, request.Asset is not null )
            {
                AnySessionReference = request.AnySessionReference
            };

            return result;
        } );
    }

    /// <summary>Imports a chosen PNG or JPEG file as a new scene.</summary>
    private void ImportFile( OpenFileDialog request )
    {
        var helper = _hooks.Picker( );
        var text = _host.LanguageText.Services.FileChoosers;
        _host.BeginAcquisition( request,
            stop => ChooseImage( request.Operation, helper, text,
                ( admitted, name ) => ImportedResult( admitted, string.IsNullOrWhiteSpace( name ) ? "Image" : name ), stop ) );
    }

    /// <summary>Inserts a chosen image file as an object, contained in the view.</summary>
    private void InsertImage( InsertImageFile request )
    {
        var helper = _hooks.Picker( );
        var text = _host.LanguageText.Services.FileChoosers;
        var viewport = _controller.State.Viewport;
        var scale = Overlay?.RasterScale ?? 1;
        var style = _controller.State.Session.Tools.StyleFor( Tool.Image );
        _host.BeginAcquisition( request,
            stop => ChooseImage( request.Operation, helper, text,
                ( admitted, _ ) => ObjectImageResult( request.Scene, admitted, viewport, scale, style, PasteOrigin.ImageFile,
                    ObjectPlacement.Contained ), stop ) );
    }

    /// <summary>Asks the user for an image file, then admits it on the worker; a closed chooser is a notice, not a failure.</summary>
    private async Task<OperationCompletion<T>> ChooseImage<T>( OperationId operation, HelperCommand? helper, FileChooserText text,
        Func<ImageAdmission, string, OperationCompletion<T>> result, CancellationToken stop ) where T : notnull
    {
        var selected = await new ImageFileImportService( _logger, text )
            .ChooseAsync( helper, stop )
            .ConfigureAwait( false );

        if ( selected is not FileChooserOutcome.Selected file )
        {
            if ( selected.Failure is { } error )
            {
                return new OperationFailure( new ImportImageFailedNotice( error ) );
            }

            return OperationCompletion<T>.Noted( WorkerNoticeId.ImportCanceled );
        }

        return await ReadChosenImage( operation, file.Path, result, stop )
            .ConfigureAwait( false );
    }

    /// <summary>Admits the chosen file once the overlay is back; the decode may then wait for the shared codec.</summary>
    private async Task<OperationCompletion<T>> ReadChosenImage<T>( OperationId operation, string path,
        Func<ImageAdmission, string, OperationCompletion<T>> result, CancellationToken stop ) where T : notnull
    {
        await _hooks.Acquisition( operation )
            .PixelsAcquired( stop )
            .ConfigureAwait( false );

        using var budget = Deadline.Start( ImageFileBudget, _time, stop );
        var admitted = _imageDecodeSlot.Run( budget.Token, ( ) => ImageFileImportService.Read( path, budget.Token ) );

        return result( admitted, Path.GetFileNameWithoutExtension( path ) );
    }

    private static OperationCompletion<ImportedImage> ImportedResult( ImageAdmission image, string name )
    {
        if ( image is { Asset: { } asset, Png: { } png } )
        {
            return new ImportedImage( asset, png, name );
        }

        return new OperationFailure( image.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ImportFailed ) );
    }
}
