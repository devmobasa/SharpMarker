using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using SkiaSharp;

namespace SharpMarker.WindowsProof;

/// <summary>
/// The passthrough candidate the plan names: a layered, click-through window of its own class that shows the canvas's last frame.
/// Avalonia's windows use CS_OWNDC, which Win32 does not allow with WS_EX_LAYERED, so the drawing window itself cannot be layered.
/// Its pixels are the session's premultiplied BGRA target, copied into a DIB and handed to UpdateLayeredWindow.
/// </summary>
[SupportedOSPlatform( "windows" )]
internal sealed unsafe class LayeredInkWindow : IDisposable
{
    private nint _context;

    private nint _bitmap;

    private nint _previous;

    private nint _bits;

    private int _width;

    private int _height;

    private bool _visible;

    internal LayeredInkWindow( )
    {
        var instance = NativeMethods.GetModuleHandle( null );
        RegisterClassOnce( instance );
        Handle = NativeMethods.CreateWindow( ( uint ) ExtendedStyles, ClassName, ClassName, NativeMethods.WsPopup, 0, 0, 0, 0, 0, 0, instance, 0 );
        if ( Handle == 0 )
        {
            throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
        }
    }

    internal nint Handle { get; private set; }

    /// <summary>Shows the frame over the given device-pixel bounds; false, with the reason logged, when Windows refused it.</summary>
    internal bool Show( SKBitmap frame, PixelRect bounds )
    {
        if ( frame.ColorType != SKColorType.Bgra8888 || frame.AlphaType != SKAlphaType.Premul )
        {
            Console.Error.WriteLine( $"Passthrough window: the canvas target is {frame.ColorType}/{frame.AlphaType}, not premultiplied BGRA." );

            return false;
        }

        if ( !EnsureSurface( frame.Width, frame.Height ) )
        {
            return false;
        }

        CopyPixels( frame );
        if ( !Update( bounds ) )
        {
            return false;
        }

        if ( !_visible )
        {
            NativeMethods.ShowWindow( Handle, NativeMethods.ShowNoActivate );
            _visible = true;
        }

        return true;
    }

    internal void Hide( )
    {
        if ( _visible )
        {
            NativeMethods.ShowWindow( Handle, NativeMethods.ShowHide );
            _visible = false;
        }
    }

    public void Dispose( )
    {
        ReleaseSurface( );
        if ( Handle != 0 )
        {
            NativeMethods.DestroyWindow( Handle );
            Handle = 0;
        }
    }

    private bool Update( PixelRect bounds )
    {
        var position = new NativeMethods.Point { X = bounds.X, Y = bounds.Y };
        var size = new NativeMethods.Size { Width = _width, Height = _height };
        var origin = new NativeMethods.Point( );
        var blend = new NativeMethods.BlendFunction
        {
            Operation = NativeMethods.SourceOver,
            ConstantAlpha = NativeMethods.OpaqueAlpha,
            AlphaFormat = NativeMethods.SourceAlpha
        };

        var screen = NativeMethods.GetDeviceContext( 0 );
        var updated = NativeMethods.UpdateLayeredWindow( Handle, screen, &position, &size, _context, &origin, 0, &blend, NativeMethods.UpdateAlpha );
        var error = Marshal.GetLastPInvokeError( );
        NativeMethods.ReleaseDeviceContext( 0, screen );
        if ( !updated )
        {
            Console.Error.WriteLine( $"Passthrough window: UpdateLayeredWindow failed (error {error})." );
        }

        return updated;
    }

    private bool EnsureSurface( int width, int height )
    {
        if ( _bitmap != 0 && width == _width && height == _height )
        {
            return true;
        }

        ReleaseSurface( );
        var header = new NativeMethods.BitmapHeader
        {
            Size = ( uint ) sizeof( NativeMethods.BitmapHeader ),
            Width = width,
            Height = -height,
            Planes = 1,
            BitCount = NativeMethods.BitsPerPixel
        };

        _context = NativeMethods.CreateCompatibleContext( 0 );
        if ( _context == 0 )
        {
            Console.Error.WriteLine( "Passthrough window: CreateCompatibleDC failed." );

            return false;
        }

        _bitmap = NativeMethods.CreateDibSection( _context, &header, NativeMethods.RgbColors, out _bits, 0, 0 );
        if ( _bitmap == 0 )
        {
            Console.Error.WriteLine( $"Passthrough window: CreateDIBSection {width}×{height} failed (error {Marshal.GetLastPInvokeError( )})." );
            ReleaseSurface( );

            return false;
        }

        _previous = NativeMethods.SelectObject( _context, _bitmap );
        if ( _previous == 0 || _previous == SelectFailed )
        {
            Console.Error.WriteLine( "Passthrough window: SelectObject failed." );
            _previous = 0;
            ReleaseSurface( );

            return false;
        }

        _width = width;
        _height = height;

        return true;
    }

    /// <summary>The DIB is top-down 32-bit BGRA with premultiplied alpha, which is the session target's own layout.</summary>
    private void CopyPixels( SKBitmap frame )
    {
        var source = ( byte* ) frame.GetPixels( );
        var destination = ( byte* ) _bits;
        var rowBytes = _width * sizeof( uint );
        for ( var row = 0; row < _height; row++ )
        {
            Buffer.MemoryCopy( source + row * frame.RowBytes, destination + row * rowBytes, rowBytes, rowBytes );
        }
    }

    private void ReleaseSurface( )
    {
        if ( _context != 0 && _previous != 0 )
        {
            NativeMethods.SelectObject( _context, _previous );
        }

        if ( _bitmap != 0 )
        {
            NativeMethods.DeleteObject( _bitmap );
        }

        if ( _context != 0 )
        {
            NativeMethods.DeleteContext( _context );
        }

        _context = 0;
        _bitmap = 0;
        _previous = 0;
        _bits = 0;
        _width = 0;
        _height = 0;
    }

    private static void RegisterClassOnce( nint instance )
    {
        if ( _registered )
        {
            return;
        }

        fixed ( char* name = ClassName )
        {
            var windowClass = new NativeMethods.WindowClass
            {
                Size = ( uint ) sizeof( NativeMethods.WindowClass ),
                Procedure = &WindowProcedure,
                Instance = instance,
                ClassName = name
            };

            if ( NativeMethods.RegisterClass( &windowClass ) == 0 )
            {
                throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
            }
        }

        _registered = true;
    }

    [UnmanagedCallersOnly]
    private static nint WindowProcedure( nint window, uint message, nint wParam, nint lParam ) =>
        NativeMethods.DefaultWindowProcedure( window, message, wParam, lParam );

    private const long ExtendedStyles = NativeMethods.WsExLayered | NativeMethods.WsExTransparent | NativeMethods.WsExToolWindow |
        NativeMethods.WsExTopmost | NativeMethods.WsExNoActivate;

    /// <summary>HGDI_ERROR, which SelectObject returns for a region it cannot select.</summary>
    private const nint SelectFailed = -1;

    private static bool _registered;

    private const string ClassName = "SharpMarker.WindowsProof.Ink";
}
