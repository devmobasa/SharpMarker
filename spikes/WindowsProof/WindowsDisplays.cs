using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using SharpMarker.DesktopPreview;
using SkiaSharp;

namespace SharpMarker.WindowsProof;

/// <summary>
/// Places the drawing window over one monitor in device pixels, checks that placement, and switches passthrough. Avalonia rebuilds
/// a window's extended styles when its properties change, so the styles the proof adds go through Avalonia's style callback.
/// Passthrough either hands the ink to a layered click-through window and gives the drawing window an empty region (Window), or adds
/// only WS_EX_TRANSPARENT and WS_EX_NOACTIVATE to the drawing window (TransparentOnly, which Win32 does not document as click-through
/// for other processes and which the proof checks).
/// </summary>
[SupportedOSPlatform( "windows" )]
internal sealed class WindowsDisplays( Func<Window?> owner, ProofPassthrough passthrough, Func<SKBitmap?> frame, Func<bool> enginePassesThrough,
    Action<string> invalidRun, bool twoWayF6 = false ) : IPreviewDisplays, IDisposable
{
    private readonly HashSet<Window> _styled = [];

    private LayeredInkWindow? _ink;

    private PreviewCanvas? _canvas;

    /// <summary>
    /// The drawing window whose input the panel released. That happens for passthrough and also while Draw gets ready or ink hides, so
    /// the engine's own state decides whether it is passthrough; the ink window shows only then, and only while the window is visible.
    /// </summary>
    private Window? _released;

    private bool _disposing;

    /// <summary>The drawing window whose region is empty because the ink window shows its frame.</summary>
    private Window? _clipped;

    public bool SupportsPreferredOutput => true;

    public IReadOnlyList<PreviewDisplay> Read( )
    {
        var displays = ReadPlacement( );

        return displays.Count > 0 ? WindowsDisplayIdentities.Attach( displays, WindowsActiveDisplays.Read( ) ) : displays;
    }

    public IReadOnlyList<PreviewDisplay> ReadPlacement( )
    {
        var displays = new List<PreviewDisplay>( );
        if ( owner( ) is not { } window )
        {
            return displays;
        }

        var seen = new HashSet<nint>( );
        foreach ( var screen in window.Screens.All )
        {
            var scale = screen.Scaling;
            if ( !double.IsFinite( scale ) || scale <= 0 )
            {
                continue;
            }

            var id = screen.TryGetPlatformHandle( )?.Handle ?? 0;
            if ( id != 0 && !seen.Add( id ) )
            {
                continue;
            }

            var output = OutputName( id );
            var friendlyName = screen.DisplayName;
            var name = string.IsNullOrWhiteSpace( friendlyName ) ? output ?? "Display" : friendlyName;
            var display = new PreviewDisplay( id, name, screen.Bounds, scale, scale, screen.IsPrimary )
            {
                OutputName = output,
                WorkingArea = screen.WorkingArea
            };

            displays.Add( display );
        }

        return displays;
    }

    public unsafe int? ReadRefreshRate( string outputName )
    {
        var mode = new NativeMethods.DisplayMode { Size = ( ushort ) sizeof( NativeMethods.DisplayMode ) };

        return NativeMethods.EnumDisplaySettings( outputName, NativeMethods.CurrentDisplaySettings, &mode ) && mode.Frequency > 1
            ? mode.Frequency
            : null;
    }

    private static unsafe string? OutputName( nint monitor )
    {
        var info = new NativeMethods.MonitorInfoEx { Size = ( uint ) sizeof( NativeMethods.MonitorInfoEx ) };

        return monitor != 0 && NativeMethods.GetMonitorInfo( monitor, &info ) && info.Device[0] != '\0' ? new( info.Device ) : null;
    }

    public void Place( Window window, PreviewDisplay display, bool windowed )
    {
        var handle = Handle( window );
        if ( windowed || handle == 0 )
        {
            return;
        }

        KeepStyles( window, handle );
        var bounds = display.Bounds;
        var placed = NativeMethods.SetWindowPosition( handle, NativeMethods.HwndTopmost, bounds.X, bounds.Y, bounds.Width, bounds.Height,
            NativeMethods.SwpNoActivate );

        Report( "SetWindowPos (place)", placed );
    }

    public bool IsValid( Window window, PreviewDisplay display, bool windowed )
    {
        if ( windowed )
        {
            return window.ClientSize.Width > 0 && window.ClientSize.Height > 0 && window.RenderScaling > 0;
        }

        return ClientBounds( window ) is { } client && client == display.Bounds && window.RenderScaling == display.LayoutScale;
    }

    public void SetInput( Window window, bool drawing, bool windowed )
    {
        var handle = Handle( window );
        if ( windowed || handle == 0 )
        {
            return;
        }

        if ( passthrough == ProofPassthrough.Window )
        {
            SwitchInkWindow( window, handle, drawing );
        }
        else
        {
            SwitchTransparentStyles( window, handle, drawing );
        }
    }

    public bool RequiresForegroundForReturn => true;

    public bool TryTakeForeground( Window window )
    {
        if ( OwnsForeground( window ) )
        {
            return true;
        }

        var handle = Handle( window );
        var asked = handle != 0 && NativeMethods.SetForegroundWindow( handle );
        var granted = OwnsForeground( window );
        Console.WriteLine( $"Foreground: {(granted ? "granted" : "denied")} (SetForegroundWindow returned {asked})" );

        return granted;
    }

    public bool OwnsForeground( Window window )
    {
        var handle = Handle( window );

        return handle != 0 && NativeMethods.GetForegroundWindow( ) == handle;
    }

    public bool IsClickThrough( Window window ) => window.IsVisible && _clipped == window;

    public void ConfigurePanel( Window window ) => window.Topmost = true;

    internal IDisposable? ExcludeScreenshotWindows( PreviewPanel panel )
    {
        // The acquisition lease has hidden the Avalonia overlay; retire its separate layered passthrough surface as well.
        LeaveInkWindow( );

        var lease = panel.SuppressCaptureControls( );
        if ( Visible( Handle( panel ) ) || Visible( Handle( panel.DrawingWindow ) ) || Visible( _ink?.Handle ?? 0 ) )
        {
            lease.Dispose( );

            return null;
        }

        return lease;
    }


    private static bool Visible( nint window ) => window != 0 && NativeMethods.IsWindowVisible( window );

    public void Dispose( )
    {
        _disposing = true;
        LeaveInkWindow( );
        _ink?.Dispose( );
        _ink = null;
    }

    private void SwitchInkWindow( Window window, nint handle, bool drawing )
    {
        if ( drawing )
        {
            _released = null;
            LeaveInkWindow( );
            Console.WriteLine( "Overlay input: draw" );

            return;
        }

        _released = window;
        if ( !enginePassesThrough( ) )
        {
            // Input released for Draw readiness or a hide: no ink window, no clipping, no foreground request.
            LeaveInkWindow( );

            return;
        }

        EnterInkWindow( window, handle );
    }

    /// <summary>
    /// Shows the frame in the ink window first, and clips the drawing window only once that worked; a refused region is freed and the
    /// drawing window stays as it was, so a failure leaves visible ink that does not pass clicks rather than no ink at all.
    /// </summary>
    private void EnterInkWindow( Window window, nint handle )
    {
        if ( !window.IsVisible || _clipped == window )
        {
            return;
        }

        _ink ??= new( );
        ListenForFrames( window );
        if ( !Refresh( ) )
        {
            Console.WriteLine( "Overlay input: passthrough waits for a frame the ink window can show; clicks do not pass through yet." );

            return;
        }

        var empty = NativeMethods.CreateRectangleRegion( 0, 0, 0, 0 );
        if ( empty == 0 || NativeMethods.SetWindowRegion( handle, empty, true ) == 0 )
        {
            Report( "CreateRectRgn or SetWindowRgn (empty)", false );
            DeleteRegion( empty );
            StopFrames( );
            _ink.Hide( );
            Console.Error.WriteLine( "Overlay input: the drawing window refused the empty region; clicks do not pass through." );

            return;
        }

        _clipped = window;
        Console.WriteLine( "Overlay input: passthrough through the layered ink window" );
    }

    /// <summary>
    /// Restores the drawing window's region before anything else, then hides the ink window and stops its refreshes. A region that
    /// cannot be restored leaves Draw clipped, so the run is invalid and ends.
    /// </summary>
    private void LeaveInkWindow( )
    {
        if ( _clipped is { } window )
        {
            if ( NativeMethods.SetWindowRegion( Handle( window ), 0, true ) == 0 )
            {
                Report( "SetWindowRgn (restore)", false );
                if ( !_disposing )
                {
                    invalidRun( "the drawing window's region could not be restored, so Draw would stay clipped" );
                }

                return;
            }

            _clipped = null;
        }

        StopFrames( );
        _ink?.Hide( );
    }

    /// <summary>Frames arrive while passthrough is pending or active: the first one the ink window can show completes the hand-off.</summary>
    private void ListenForFrames( Window window )
    {
        if ( _canvas is null && window.Content is PreviewCanvas canvas )
        {
            _canvas = canvas;
            canvas.FrameCopied += FrameComposed;
        }
    }

    private void StopFrames( )
    {
        if ( _canvas is { } canvas )
        {
            canvas.FrameCopied -= FrameComposed;
            _canvas = null;
        }
    }

    private void FrameComposed( )
    {
        if ( IsPassingThrough( out var window ) && _clipped != window && passthrough == ProofPassthrough.Window )
        {
            EnterInkWindow( window, Handle( window ) );

            return;
        }

        Refresh( );
    }

    /// <summary>The panel released the drawing window's input, the window is visible, and the engine says it is passing through.</summary>
    private bool IsPassingThrough( [System.Diagnostics.CodeAnalysis.NotNullWhen( true )] out Window? window )
    {
        window = _released is { IsVisible: true } released && enginePassesThrough( ) ? released : null;

        return window is not null;
    }

    /// <summary>Hiding the drawing window takes the ink window down with it; showing it again resumes a passthrough that was asked for.</summary>
    private void FollowVisibility( Window window )
    {
        if ( !window.IsVisible )
        {
            if ( _clipped == window || _released == window )
            {
                LeaveInkWindow( );
            }

            return;
        }

        if ( _released == window && passthrough == ProofPassthrough.Window && enginePassesThrough( ) )
        {
            EnterInkWindow( window, Handle( window ) );
        }
    }

    private bool Refresh( )
    {
        if ( !IsPassingThrough( out var window ) || _ink is null )
        {
            return false;
        }

        if ( frame( ) is not { } bitmap || ClientBounds( window ) is not { } bounds )
        {
            return false;
        }

        return _ink.Show( bitmap, bounds );
    }

    private static void DeleteRegion( nint region )
    {
        if ( region != 0 )
        {
            NativeMethods.DeleteObject( region );
        }
    }

    private void SwitchTransparentStyles( Window window, nint handle, bool drawing )
    {
        var passes = !drawing && enginePassesThrough( );
        var styles = passes ? Style( handle ) | TransparentStyles : Style( handle ) & ~TransparentStyles;
        _released = drawing ? null : window;
        SetStyle( handle, styles );
        Report( "SetWindowPos (restyle)", NativeMethods.SetWindowPosition( handle, 0, 0, 0, 0, 0, RestyleFlags ) );
        Console.WriteLine( $"Overlay input: {(passes ? "passthrough, transparent style only" : "no passthrough")}, extended styles 0x{Style( handle ):X8}" );
    }

    /// <summary>Adds the tool-window style, and the transparent styles while passing through, every time Avalonia rebuilds the styles.</summary>
    private void KeepStyles( Window window, nint handle )
    {
        if ( !_styled.Add( window ) )
        {
            return;
        }

        if ( twoWayF6 )
        {
            Win32Properties.AddWndProcHookCallback( window, IgnoreF6Repeat );
        }

        Win32Properties.AddWindowStylesCallback( window, ( style, extended ) => (style, AddedStyles( extended )) );
        window.PropertyChanged += ( _, change ) =>
        {
            if ( change.Property == Visual.IsVisibleProperty )
            {
                FollowVisibility( window );
            }
        };

        SetStyle( handle, AddedStyles( ( uint ) Style( handle ) ) );
        var styles = Style( handle );
        var composition = (styles & NativeMethods.WsExNoRedirectionBitmap) != 0 ? "no redirection bitmap (composition)" : "redirection surface";
        Console.WriteLine( $"Overlay window: extended styles 0x{styles:X8}, {composition}" );
    }

    private static nint IgnoreF6Repeat( nint hwnd, uint message, nint wParam, nint lParam, ref bool handled )
    {
        if ( message == KeyDownMessage && WindowsKeys.IsF6Repeat( wParam, lParam ) )
        {
            handled = true;
        }

        return 0;
    }

    private const uint KeyDownMessage = 0x0100; // WM_KEYDOWN

    private uint AddedStyles( uint extended )
    {
        var styles = extended | ( uint ) NativeMethods.WsExToolWindow;
        if ( passthrough == ProofPassthrough.TransparentOnly && _released is not null && enginePassesThrough( ) )
        {
            styles |= ( uint ) TransparentStyles;
        }

        return styles;
    }

    /// <summary>The client area in screen pixels; the process is per-monitor DPI aware, so these are physical pixels.</summary>
    private static PixelRect? ClientBounds( Window window )
    {
        var handle = Handle( window );
        if ( handle == 0 || !NativeMethods.GetClientRectangle( handle, out var client ) )
        {
            return null;
        }

        var origin = new NativeMethods.Point( );
        if ( !NativeMethods.ClientToScreen( handle, ref origin ) )
        {
            return null;
        }

        return new PixelRect( origin.X, origin.Y, client.Right - client.Left, client.Bottom - client.Top );
    }

    private static void SetStyle( nint handle, long styles )
    {
        var previous = NativeMethods.SetWindowLong( handle, NativeMethods.GwlExStyle, ( nint ) styles );
        Report( "SetWindowLongPtr (extended styles)", previous != 0 || Marshal.GetLastPInvokeError( ) == 0 );
    }

    private static void Report( string call, bool succeeded )
    {
        if ( !succeeded )
        {
            Console.Error.WriteLine( $"{call} failed (error {Marshal.GetLastPInvokeError( )})." );
        }
    }

    private static long Style( nint handle ) => NativeMethods.GetWindowLong( handle, NativeMethods.GwlExStyle );

    private static nint Handle( Window window ) => window.TryGetPlatformHandle( )?.Handle ?? 0;

    private const long TransparentStyles = NativeMethods.WsExTransparent | NativeMethods.WsExNoActivate;

    /// <summary>Applies changed extended styles without moving, resizing, reordering or activating the window.</summary>
    private const uint RestyleFlags = NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate |
        NativeMethods.SwpFrameChanged;
}
