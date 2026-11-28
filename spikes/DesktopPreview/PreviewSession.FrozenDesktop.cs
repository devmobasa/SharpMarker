using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    private ImmutableDictionary<AssetId, RasterPixels> _frozenPixels = ImmutableDictionary<AssetId, RasterPixels>.Empty;

    private ImmutableDictionary<AssetId, ReadOnlyMemory<byte>> _frozenPngs = ImmutableDictionary<AssetId, ReadOnlyMemory<byte>>.Empty;

    private AssetId? _frozenAsset;

    private Task RunBackgroundCapture( CaptureBackground request )
    {
        CheckOwner( );

        if ( Display.DisplayCapture is { } displayCapture )
        {
            return Display.RunDisplayFreeze( request, displayCapture );
        }

        var controller = Controller;
        var capture = ScreenCapture;
        var kept = request.KeptAsset is { } asset && _frozenAsset == asset ? ReadFrozenPixels( asset ) : null;
        var target = ReadCaptureTarget( );
        if ( _disposed || !ReferenceEquals( controller, Controller ) )
        {
            return Task.CompletedTask;
        }

        if ( IsPickingTextRegion( request ) )
        {
            _captureRetryCommand = CommandNames.CopyTextFromScreen;
        }
        else if ( !IsPickingCaptureRegion( ) )
        {
            _captureRetryCommand = request.RequireVerified || request.Redaction ? CommandNames.ToggleFreeze : CommandNames.ZoomIn;
        }

        return RunOperation( request, async stop =>
        {
            OperationCompletion<FrozenCaptured> result;
            if ( capture is null )
            {
                result = request.Fail( new MacCaptureNotice( MacCaptureFailure.Unavailable ) );
            }
            else if ( target is null )
            {
                result = request.Fail( new MacCaptureNotice( MacCaptureFailure.DisplayChanged ) );
            }
            else if ( request.KeptAsset is not null && kept is null )
            {
                result = request.Fail( WorkerNoticeId.DesktopCaptureFailed );
            }
            else
            {
                var captured = await capture.CaptureBackgroundAsync( target, stop );
                result = BackgroundResult( request, captured, kept );
            }

            if ( IsOperationCurrent( controller, request.Operation, stop ) )
            {
                if ( result.Failure is not null )
                {
                    CapturePermissionDenied = result.Failure.Feedback is MacCaptureNotice { Reason: MacCaptureFailure.PermissionDenied };
                    TellHostNotice( result.Describe( controller.UiText ) );
                }
            }

            return result;
        }, suppress: true );
    }

    private static OperationCompletion<FrozenCaptured> BackgroundResult( CaptureBackground request, MacCaptureResult result, RasterPixels? kept )
    {
        if ( result.Frame is not { } frame )
        {
            return request.Fail( new MacCaptureNotice( result.Failure ) );
        }

        // One canvas participates on Mac. EveryMonitor therefore has no other participating output to capture.
        var asset = request.KeptAsset ?? NewFrozenAsset( );
        var pixels = kept ?? new RasterPixels( frame.Width, frame.Height, frame.Bgra.AsMemory( ) );

        return new FrozenCaptured( request.Scene, new( asset, true ), ReadOnlyMemory<byte>.Empty, pixels );
    }

    internal static AssetId NewFrozenAsset( ) => new( Convert.ToHexStringLower( RandomNumberGenerator.GetBytes( FreezeNames.AssetIdBytes ) ) );

    private bool HasFrozenAsset( AssetId asset ) => _frozenPixels.ContainsKey( asset ) || _frozenPngs.ContainsKey( asset );

    private RasterPixels? ReadFrozenPixels( AssetId asset ) => _frozenPixels.TryGetValue( asset, out var pixels ) ? pixels : null;

    private ReadOnlyMemory<byte>? ReadFrozenPng( AssetId asset ) => _frozenPngs.TryGetValue( asset, out var png ) ? png : null;

    private void ExecuteFrozenEffect( Effect effect )
    {
        switch ( effect )
        {
            case InstallFrozenAsset frozen:
                InstallFrozenDesktop( frozen );

                break;
            case SwitchFrozenDesktop switched:
                _frozenAsset = HasFrozenAsset( switched.Asset ) ? switched.Asset : null;
                InvalidateImage( switched.Asset );

                break;
            case ClearFrozenAsset:
                ClearFrozenDesktop( );

                break;
            default:
                throw new InvalidOperationException( "Unhandled frozen desktop effect." );
        }
    }

    private void InstallFrozenDesktop( InstallFrozenAsset frozen )
    {
        var displayFreeze = Display.Freeze?.Asset == frozen.Asset ? Display.Freeze : null;
        ClearFrozenDesktop( );
        Display.Freeze = displayFreeze;
        _frozenAsset = frozen.Asset;
        if ( !frozen.Png.IsEmpty )
        {
            _frozenPngs = _frozenPngs.Add( frozen.Asset, frozen.Png );
        }

        if ( frozen.Pixels is { } pixels )
        {
            _frozenPixels = _frozenPixels.SetItem( frozen.Asset, pixels );
        }

        foreach ( var tile in frozen.Tiles )
        {
            _frozenPixels = _frozenPixels.SetItem( tile.Asset, tile.Pixels );
        }

        foreach ( var asset in FrozenAssetIds( ) )
        {
            InvalidateImage( asset );
        }

        CapturePermissionDenied = false;
        TellHostNotice( Controller.State.Notices.Text ?? "" );
    }

    private void ClearFrozenDesktop( )
    {
        var assets = FrozenAssetIds( );
        _frozenAsset = null;
        Display.Freeze = null;
        _frozenPixels = ImmutableDictionary<AssetId, RasterPixels>.Empty;
        _frozenPngs = ImmutableDictionary<AssetId, ReadOnlyMemory<byte>>.Empty;

        foreach ( var asset in assets )
        {
            _presentation.InvalidateImages( asset );
        }
    }

    private AssetId[] FrozenAssetIds( ) => _frozenPixels.Keys
        .Union( _frozenPngs.Keys )
        .ToArray( );

    private static class FreezeNames
    {
        internal const int AssetIdBytes = 32;
    }
}
