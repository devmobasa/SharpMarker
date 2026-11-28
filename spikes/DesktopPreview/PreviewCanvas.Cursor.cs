using Avalonia.Input;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas
{
    private Cursor? _ownedCursor;

    private StandardCursorType? _cursorType;

    internal void SetCursorShape( string shape )
    {
        if ( _disposed )
        {
            return;
        }

        var type = CursorType( shape );
        if ( type == _cursorType )
        {
            return;
        }

        var previous = _ownedCursor;
        _ownedCursor = new( type );
        _cursorType = type;
        Cursor = _ownedCursor;
        previous?.Dispose( );
    }

    private void DisposeCursor( )
    {
        Cursor = null;
        _ownedCursor?.Dispose( );
        _ownedCursor = null;
        _cursorType = null;
    }

    private static StandardCursorType CursorType( string shape ) => shape switch
    {
        "default" => StandardCursorType.Arrow,
        "text" => StandardCursorType.Ibeam,
        "pointer" or "grab" or "grabbing" => StandardCursorType.Hand,
        "move" => StandardCursorType.SizeAll,
        InteractionTokens.ProtocolNames.EwResize => StandardCursorType.SizeWestEast,
        InteractionTokens.ProtocolNames.NsResize => StandardCursorType.SizeNorthSouth,
        InteractionTokens.ProtocolNames.NwseResize => StandardCursorType.TopLeftCorner,
        InteractionTokens.ProtocolNames.NeswResize => StandardCursorType.TopRightCorner,
        _ => StandardCursorType.Cross
    };
}
