using CursorShape;
using global::Wayland;

namespace SharpMarker.Platform.Wayland;

/// <summary>The image of the mouse pointer: the shape the overlay asks for, or none while a capture frame shows.</summary>
internal sealed class SeatCursor( WaylandConnection connection ) : IDisposable
{
    private const string DefaultName = "default";

    /// <summary>Stands for the hidden pointer in <see cref="_sent"/>; no shape has this name.</summary>
    private const string HiddenImage = "";

    private WlPointer? _pointer;

    /// <summary>Null when the compositor has no cursor shapes; <see cref="_pictures"/> stand in for them then.</summary>
    private WpCursorShapeDeviceV1? _shapes;

    private readonly PictureCursor _pictures = new( connection );

    /// <summary>What the compositor was told since the pointer entered, or null when it has to be told again.</summary>
    private string? _sent;

    /// <summary>The shape the overlay asks for, which pens show too.</summary>
    internal string Name { get; set; } = DefaultName;

    /// <summary>A capture frame shows, so no device of the seat may show a cursor.</summary>
    internal bool Hidden { get; set; }

    internal void Rebind( WlPointer? pointer )
    {
        Dispose( );
        _pointer = pointer;
        if ( pointer is not null )
        {
            _shapes = connection.CursorShapes?.GetPointer( pointer );
        }
    }

    /// <summary>The compositor forgets the image when the pointer enters a surface, so the next refresh sends it again.</summary>
    internal void Forget( ) => _sent = null;

    /// <summary>Sends the image when it changed.</summary>
    /// <param name="serial">The serial of the enter that lets the overlay set the image, or null while the pointer is elsewhere.</param>
    /// <param name="scale">The scale of the monitor under the pointer.</param>
    internal void Refresh( uint? serial, int scale )
    {
        var image = Hidden ? HiddenImage : Name;
        if ( serial is not { } entered || _pointer is null || _sent == image )
        {
            return;
        }

        _sent = image;
        if ( Hidden )
        {
            _pointer.SetCursor( entered, null, 0, 0 );
        }
        else if ( _shapes is not null )
        {
            _shapes.SetShape( entered, CursorShapeMapping.ShapeFor( Name ) );
        }
        else
        {
            _pictures.Show( _pointer, entered, CursorShapeMapping.PictureFor( Name ), scale );
        }
    }

    public void Dispose( )
    {
        _shapes?.Destroy( );
        _shapes = null;
        _pictures.Dispose( );
    }
}
