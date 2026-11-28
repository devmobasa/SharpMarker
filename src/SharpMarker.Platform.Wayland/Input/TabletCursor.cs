using CursorShape;
using TabletUnstable;

namespace SharpMarker.Platform.Wayland;

/// <summary>Owns a tablet tool's cursor proxy, proximity serial and capture-hide state.</summary>
internal sealed class TabletCursor : IDisposable
{
    private readonly ZwpTabletToolV2 _tool;

    private readonly WpCursorShapeDeviceV1? _cursor;

    private uint _serial;

    private bool _wasHidden;

    private string? _sentName;

    internal TabletCursor( ZwpTabletToolV2 tool, WpCursorShapeManagerV1? shapes )
    {
        _tool = tool;
        _cursor = shapes?.GetTabletToolV2( tool );
    }

    internal void Enter( uint serial )
    {
        _serial = serial;
        _sentName = null;
        _wasHidden = false;
    }

    internal void Refresh( bool hidden, string name )
    {
        if ( _cursor is null )
        {
            return;
        }

        if ( hidden )
        {
            if ( !_wasHidden )
            {
                _tool.SetCursor( _serial, null, 0, 0 );
                _wasHidden = true;
                _sentName = null;
            }

            return;
        }

        if ( _wasHidden || _sentName != name )
        {
            _cursor.SetShape( _serial, CursorShapeMapping.ShapeFor( name ) );
            _wasHidden = false;
            _sentName = name;
        }
    }

    public void Dispose( ) => _cursor?.Destroy( );
}
