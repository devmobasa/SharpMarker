using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewSession
{
    private FrameComposer CreateComposer( InteractionController controller ) => FrameComposer.ForController( controller, Frozen.ReadPng,
        decodedAssets: ReadRenderPixels, backgroundPending: IsRenderBackgroundPending, pixelsConsumed: _decodes.Coordinator.PixelsConsumed );

    private bool IsRenderBackgroundPending( AssetId asset ) => !Frozen.HasAsset( asset ) && _decodes.Coordinator.IsPending( asset );

    private RasterPixels? ReadRenderPixels( AssetId asset ) => Frozen.ReadPixels( asset ) ?? _decodes.Coordinator.ReadPixels( asset );

    internal bool HoldsImage( AssetId asset ) => _presentation.HoldsImage( asset );

    internal void InvalidateImage( AssetId? asset = null )
    {
        _presentation.InvalidateImages( asset );
        NotifyOperationChanged( );
    }

    internal void PauseImageDecodes( ) => _decodes.Pause( );

    internal SessionImageDecodes Decodes => _decodes;

    internal ImmutableDictionary<AssetId, byte[]> ImageAssets { get; private set; } = ImmutableDictionary<AssetId, byte[]>.Empty;

    internal Func<Session, StoredSession>? RetainAssetsRequested { get; set; }

    internal Func<LoadImage, Func<CancellationToken, OperationCompletion>>? ReloadImageRequested
    {
        get => Imports.ReloadImageRequested;
        set => Imports.ReloadImageRequested = value;
    }

    internal Func<CancellationToken, Task<string?>>? ImageFileRequested
    {
        get => Imports.ImageFileRequested;
        set => Imports.ImageFileRequested = value;
    }

    internal Func<CancellationToken, Task<string?>>? PdfFileRequested
    {
        get => Imports.PdfFileRequested;
        set => Imports.PdfFileRequested = value;
    }

    internal PreviewPdfImporter PdfImporter
    {
        get => Imports.PdfImporter;
        set => Imports.PdfImporter = value;
    }

    internal PreviewAssetSnapshot CaptureAssets( Session snapshot ) => new( RetainAssetsRequested?.Invoke( snapshot ), ImageAssets );

    internal void ImagesPersisted( StoredSession stored ) => ImageAssets = ImageAssets.RemoveRange( stored.RetainedAssets.Keys );

    internal Task ImageWork => Imports.ImageWork;

    internal Task PdfWork => Imports.PdfWork;

    private void ExecuteImageEffect( Effect effect )
    {
        switch ( effect )
        {
            case InstallImageAsset installed:
                ImageAssets = ImageAssets.SetItem( installed.Asset, installed.Png.ToArray( ) );
                Controller.ImageRestored( installed.Asset );
                _decodes.Coordinator.AssetInstalled( installed.Asset );
                InvalidateImage( installed.Asset );
                if ( ReferenceEquals( Snapshot, _lastSnapshot ) )
                {
                    DrawingChanged?.Invoke( );
                }

                break;
            case InstallObjectPixels pixels:
                _decodes.InstallObject( pixels );

                break;
            case InstallBackgroundPixels pixels:
                _decodes.Coordinator.InstallBackground( pixels );

                break;
            case DecodeObjectImage decode:
                _decodes.Coordinator.StartObject( decode );

                break;
            case DecodeBackgroundImage decode:
                _decodes.Coordinator.StartBackground( decode, null );

                break;
            case LoadImage reload:
                Imports.ReloadImage( reload );

                break;
            default:
                Imports.ChooseImage( ( OperationRequest ) effect );

                break;
        }
    }
}
