using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// The pointer's image on a compositor without cursor shapes: one of the overlay's own pictures, on a surface made for it. Without an
/// image of its own the pointer would keep the one the last window gave it, or show none.
/// </summary>
internal sealed class PictureCursor( WaylandConnection connection ) : IDisposable
{
    /// <summary>The first version of wl_surface whose buffers can have a scale.</summary>
    private const int BufferScaleVersion = 3;

    /// <summary>A monitor with a larger scale enlarges this one.</summary>
    private const int LargestScale = 2;

    private readonly Dictionary<(CursorPicture Picture, int Scale), ShmBuffer> _drawn = [];

    private WlSurface? _surface;

    /// <param name="pointer">The pointer that shows the picture.</param>
    /// <param name="serial">The serial of the enter that lets the overlay set the image.</param>
    /// <param name="picture">What the pointer shows from now on.</param>
    /// <param name="scale">The scale of the monitor under the pointer.</param>
    internal void Show( WlPointer pointer, uint serial, CursorPicture picture, int scale )
    {
        var surface = _surface ??= connection.Compositor!.CreateBoundSurface( );
        var drawnScale = surface.Version >= BufferScaleVersion ? Math.Clamp( scale, 1, LargestScale ) : 1;
        var image = Drawn( picture, drawnScale );

        pointer.SetCursor( serial, surface, picture.Hotspot.X, picture.Hotspot.Y );
        if ( surface.Version >= BufferScaleVersion )
        {
            surface.SetBufferScale( drawnScale );
        }

        // Hiding the pointer unmaps the surface, so the image is attached every time.
        surface.Attach( image.Buffer, 0, 0 );
        surface.Damage( 0, 0, CursorPicture.Size, CursorPicture.Size );
        surface.Commit( );
    }

    private ShmBuffer Drawn( CursorPicture picture, int scale )
    {
        if ( _drawn.TryGetValue( (picture, scale), out var image ) )
        {
            return image;
        }

        image = new( connection.Shm!, CursorPicture.Size * scale, CursorPicture.Size * scale, lockPages: false, NullLogger.Instance );
        picture.Draw( image.Bitmap, scale );
        _drawn.Add( (picture, scale), image );

        return image;
    }

    public void Dispose( )
    {
        _surface?.Destroy( );
        _surface = null;
        foreach ( var image in _drawn.Values )
        {
            image.Dispose( );
        }

        _drawn.Clear( );
    }
}
