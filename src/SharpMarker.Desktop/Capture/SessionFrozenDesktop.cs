using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed class SessionFrozenDesktop
{
    private readonly PreviewSession _session;

    private ImmutableDictionary<AssetId, RasterPixels> _frozenPixels = ImmutableDictionary<AssetId, RasterPixels>.Empty;

    private ImmutableDictionary<AssetId, ReadOnlyMemory<byte>> _frozenPngs = ImmutableDictionary<AssetId, ReadOnlyMemory<byte>>.Empty;

    private AssetId? _frozenAsset;

    internal SessionFrozenDesktop( PreviewSession session )
    {
        ArgumentNullException.ThrowIfNull( session );

        _session = session;
    }

    internal AssetId? CurrentAsset => _frozenAsset;

    internal bool HasAsset( AssetId asset ) => _frozenPixels.ContainsKey( asset ) || _frozenPngs.ContainsKey( asset );

    internal RasterPixels? ReadPixels( AssetId asset ) => _frozenPixels.TryGetValue( asset, out var pixels ) ? pixels : null;

    internal ReadOnlyMemory<byte>? ReadPng( AssetId asset ) => _frozenPngs.TryGetValue( asset, out var png ) ? png : null;

    internal PreviewCaptureAssets CaptureAssets( PreviewAssetSnapshot retained ) => new( retained, _frozenPixels, _frozenPngs );

    internal void ExecuteEffect( Effect effect )
    {
        switch ( effect )
        {
            case InstallFrozenAsset frozen:
                Install( frozen );

                break;
            case SwitchFrozenDesktop switched:
                _frozenAsset = HasAsset( switched.Asset ) ? switched.Asset : null;
                SyncToCoordinator( _session.Decodes.Coordinator );
                _session.InvalidateImage( switched.Asset );

                break;
            case ClearFrozenAsset:
                Clear( );

                break;
            default:
                throw new InvalidOperationException( "Unhandled frozen desktop effect." );
        }
    }

    internal void Clear( )
    {
        var assets = FrozenAssetIds( );
        _frozenAsset = null;
        _session.Capture.Display.Freeze = null;
        _frozenPixels = ImmutableDictionary<AssetId, RasterPixels>.Empty;
        _frozenPngs = ImmutableDictionary<AssetId, ReadOnlyMemory<byte>>.Empty;
        _session.Decodes.Coordinator.ClearFrozenTiles( );

        foreach ( var asset in assets )
        {
            _session.InvalidatePresentationImages( asset );
        }
    }

    internal void SyncToCoordinator( ImageDecodeCoordinator coordinator )
    {
        if ( _frozenAsset is { } asset && ReadPixels( asset ) is { } pixels )
        {
            coordinator.InstallFrozen( asset, pixels );
        }

        var other = _frozenAsset is { } active ? _frozenPixels.Remove( active ) : _frozenPixels;
        coordinator.InstallFrozenTiles( [.. other.Select( static pair => new FrozenTilePixels( pair.Key, pair.Value ) )] );
    }

    private void Install( InstallFrozenAsset frozen )
    {
        var displayFreeze = _session.Capture.Display.Freeze?.Asset == frozen.Asset ? _session.Capture.Display.Freeze : null;
        Clear( );
        _session.Capture.Display.Freeze = displayFreeze;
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

        SyncToCoordinator( _session.Decodes.Coordinator );

        foreach ( var asset in FrozenAssetIds( ) )
        {
            _session.InvalidateImage( asset );
        }

        _session.Capture.SetCapturePermissionDenied( false );
        _session.TellHostNotice( _session.Controller.State.Notices.Text ?? "" );
    }

    private AssetId[] FrozenAssetIds( ) => _frozenPixels.Keys
        .Union( _frozenPngs.Keys )
        .ToArray( );
}
