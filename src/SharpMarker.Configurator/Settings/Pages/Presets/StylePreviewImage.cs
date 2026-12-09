using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Reuses a premultiplied bitmap and coalesces draft edits into one render-priority callback while visible.</summary>
internal sealed class StylePreviewImage : Image, IDisposable
{
    private const double Dpi = 96;

    private const int BytesPerPixel = 4;

    private readonly Func<int, int, double, RasterPixels> _render;

    private readonly Action<string?> _failure;

    private WriteableBitmap? _bitmap;

    private object? _requested;

    private object? _painted;

    private (int Width, int Height, double Scale) _size;

    private bool _queued;

    private bool _disposed;

    internal StylePreviewImage( string name, Func<int, int, double, RasterPixels> render, Action<string?> failure )
    {
        Name = name;
        _render = render;
        _failure = failure;
        Stretch = Stretch.Fill;
        AttachedToVisualTree += ( _, _ ) => Request( );
        SizeChanged += ( _, _ ) => Request( );
        PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == IsVisibleProperty )
            {
                Request( );
            }
        };
    }

    internal int RenderCount { get; private set; }

    // Image normally arranges to zero before it has a source. The first raster needs the allocated box instead.
    protected override Size ArrangeOverride( Size finalSize ) => finalSize;

    internal void Show( object? content )
    {
        _requested = content;
        Request( );
    }

    internal void Request( )
    {
        if ( _queued || !CanRender( ) )
        {
            return;
        }

        _queued = true;
        Dispatcher.UIThread.Post( Paint, DispatcherPriority.Render );
    }

    private void Paint( )
    {
        _queued = false;
        if ( !CanRender( ) || !HasRenderArea( ) )
        {
            return;
        }

        var scale = TopLevel.GetTopLevel( this )?.RenderScaling ?? 1;
        var size = (( int ) Math.Ceiling( Bounds.Width ), ( int ) Math.Ceiling( Bounds.Height ), scale);
        if ( Equals( _painted, _requested ) && _size == size )
        {
            return;
        }

        try
        {
            var pixels = _render( size.Item1, size.Item2, scale );
            Copy( pixels );
            _painted = _requested;
            _size = size;
            RenderCount++;
            _failure( null );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            _failure( error.Message );
        }
    }

    private bool CanRender( ) => !_disposed && _requested is not null && VisualRoot is not null && IsEffectivelyVisible;

    private bool HasRenderArea( ) => Bounds.Width > 0 && Bounds.Height > 0;

    private void Copy( RasterPixels pixels )
    {
        var size = new PixelSize( pixels.Width, pixels.Height );
        if ( _bitmap is null || _bitmap.PixelSize != size )
        {
            Source = null;
            _bitmap?.Dispose( );
            // Image stretches the full pixel rectangle into its logical box; display scaling is already in the pixel dimensions.
            _bitmap = new WriteableBitmap( size, new Vector( Dpi, Dpi ), PixelFormat.Bgra8888, AlphaFormat.Premul );
        }

        using var target = _bitmap.Lock( );
        var stride = pixels.Width * BytesPerPixel;
        var hasArray = MemoryMarshal.TryGetArray( pixels.Bgra, out var source );
        var rowBuffer = hasArray ? Array.Empty<byte>( ) : new byte[stride];
        for ( var row = 0; row < pixels.Height; row++ )
        {
            if ( hasArray )
            {
                Marshal.Copy( source.Array!, source.Offset + row * stride, target.Address + row * target.RowBytes, stride );
            }
            else
            {
                pixels.Bgra.Span
                    .Slice( row * stride, stride )
                    .CopyTo( rowBuffer );
                Marshal.Copy( rowBuffer, 0, target.Address + row * target.RowBytes, stride );
            }
        }

        Source = _bitmap;
        InvalidateVisual( );
    }

    public void Dispose( )
    {
        _disposed = true;
        Source = null;
        _bitmap?.Dispose( );
        _bitmap = null;
    }
}
