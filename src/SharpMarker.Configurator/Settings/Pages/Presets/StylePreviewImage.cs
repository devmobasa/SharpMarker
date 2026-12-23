using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Domain;
using SharpMarker.Foundation;

namespace SharpMarker.Configurator;

/// <summary>Reuses a premultiplied bitmap and coalesces draft edits into one render-priority callback while in the viewport.</summary>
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

    private Rect _effectiveViewport;

    private bool _queued;

    private bool _disposed;

    internal StylePreviewImage( string name, Func<int, int, double, RasterPixels> render, Action<string?> failure )
    {
        Name = name;
        _render = render;
        _failure = failure;
        Stretch = Stretch.Fill;
        EffectiveViewportChanged += ( _, args ) =>
        {
            _effectiveViewport = args.EffectiveViewport;
            Request( );
        };

        DetachedFromVisualTree += ( _, _ ) => _effectiveViewport = default;
        LayoutUpdated += ( _, _ ) => Request( );
    }

    internal int RenderCount { get; private set; }

    internal bool IsInViewport => IsEffectivelyVisible && Bounds.Width > 0 && Bounds.Height > 0 &&
        _effectiveViewport.Intersects( new Rect( Bounds.Size ) );

    // Image normally arranges to zero before it has a source. The first raster needs the allocated box instead.
    protected override Size ArrangeOverride( Size finalSize ) => finalSize;

    internal void Show( object? content )
    {
        _requested = content;
        Request( );
    }

    internal static void RequestVisible( Visual root )
    {
        foreach ( var image in root.GetVisualDescendants( ).OfType<StylePreviewImage>( ) )
        {
            image.Request( );
        }
    }

    private void Request( )
    {
        if ( _queued || !CanRender( ) || IsCurrent( RenderSize( ) ) )
        {
            return;
        }

        _queued = true;
        Dispatcher.UIThread.Post( Paint, DispatcherPriority.Render );
    }

    private void Paint( )
    {
        _queued = false;
        if ( !CanRender( ) )
        {
            return;
        }

        var size = RenderSize( );
        if ( IsCurrent( size ) )
        {
            return;
        }

        try
        {
            var pixels = _render( size.Width, size.Height, size.Scale );
            Copy( pixels );
            _painted = _requested;
            _size = size;
            RenderCount++;
            _failure( null );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _failure( error.Message );
        }
    }

    private bool CanRender( ) => !_disposed && _requested is not null && VisualRoot is not null && IsInViewport;

    private bool IsCurrent( (int Width, int Height, double Scale) size ) => Equals( _painted, _requested ) && _size == size;

    private (int Width, int Height, double Scale) RenderSize( ) =>
        (( int ) Math.Ceiling( Bounds.Width ), ( int ) Math.Ceiling( Bounds.Height ), TopLevel.GetTopLevel( this )?.RenderScaling ?? 1);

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
