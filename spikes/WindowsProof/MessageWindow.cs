using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Threading;

namespace SharpMarker.WindowsProof;

/// <summary>
/// A hidden top-level window on the UI thread that receives hotkeys, session changes and power broadcasts. Broadcasts reach only
/// top-level windows, so this is not a message-only window. Avalonia's message loop on the same thread dispatches its messages.
/// </summary>
[SupportedOSPlatform( "windows" )]
internal sealed unsafe class MessageWindow : IDisposable
{
    private GCHandle _self;

    internal MessageWindow( )
    {
        Dispatcher.UIThread.VerifyAccess( );

        var instance = NativeMethods.GetModuleHandle( null );
        RegisterClassOnce( instance );
        Handle = NativeMethods.CreateWindow( ( uint ) NativeMethods.WsExToolWindow, ClassName, ClassName, NativeMethods.WsPopup, 0, 0, 0, 0, 0, 0,
            instance, 0 );
        if ( Handle == 0 )
        {
            throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
        }

        _self = GCHandle.Alloc( this );
        var previous = NativeMethods.SetWindowLong( Handle, NativeMethods.GwlpUserData, GCHandle.ToIntPtr( _self ) );
        var error = Marshal.GetLastPInvokeError( );
        if ( previous == 0 && error != 0 )
        {
            _self.Free( );
            NativeMethods.DestroyWindow( Handle );
            Handle = 0;

            throw new Win32Exception( error );
        }
    }

    internal nint Handle { get; private set; }

    internal event Action<int>? HotKeyPressed;

    internal event Action<int>? SessionChanged;

    internal event Action<int>? PowerChanged;

    internal event Action<int>? DisplayStateChanged;

    /// <summary>Receives an unexpected failure from a message handler, after the message has returned.</summary>
    internal Action<Exception>? Faulted { get; set; }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( Handle == 0 )
        {
            return;
        }

        var previous = NativeMethods.SetWindowLong( Handle, NativeMethods.GwlpUserData, 0 );
        if ( previous == 0 && Marshal.GetLastPInvokeError( ) != 0 )
        {
            Console.Error.WriteLine( $"Message window: clearing its target failed (error {Marshal.GetLastPInvokeError( )})." );
        }

        NativeMethods.DestroyWindow( Handle );
        Handle = 0;
        _self.Free( );
    }

    private void Receive( uint message, nint wParam, nint lParam )
    {
        if ( message == NativeMethods.WmHotKey )
        {
            HotKeyPressed?.Invoke( ( int ) wParam );

            return;
        }

        if ( message == NativeMethods.WmWtsSessionChange )
        {
            SessionChanged?.Invoke( ( int ) wParam );

            return;
        }

        if ( message == NativeMethods.WmPowerBroadcast )
        {
            ReceivePower( ( int ) wParam, lParam );
        }
    }

    private void ReceivePower( int code, nint lParam )
    {
        if ( code != NativeMethods.PbtPowerSettingChange )
        {
            PowerChanged?.Invoke( code );

            return;
        }

        var setting = ( NativeMethods.PowerSetting* ) lParam;
        if ( IsDisplayState( setting ) )
        {
            DisplayStateChanged?.Invoke( setting->Data );
        }
    }

    private static bool IsDisplayState( NativeMethods.PowerSetting* setting ) =>
        setting is not null && setting->Setting == NativeMethods.SessionDisplayStatus && setting->DataLength >= sizeof( int );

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
    private static nint WindowProcedure( nint window, uint message, nint wParam, nint lParam )
    {
        var target = Target( window );
        try
        {
            target?.Receive( message, wParam, lParam );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( $"Window message {message:X4} failed: {error}" );
            if ( target?.Faulted is { } faulted )
            {
                Dispatcher.UIThread.Post( ( ) => faulted( error ) );
            }
        }

        if ( message == NativeMethods.WmPowerBroadcast )
        {
            return NativeMethods.PowerBroadcastHandled;
        }

        return NativeMethods.DefaultWindowProcedure( window, message, wParam, lParam );
    }

    private static MessageWindow? Target( nint window )
    {
        var context = NativeMethods.GetWindowLong( window, NativeMethods.GwlpUserData );
        if ( context == 0 )
        {
            return null;
        }

        return GCHandle.FromIntPtr( context ).Target as MessageWindow;
    }

    private static bool _registered;

    private const string ClassName = "SharpMarker.WindowsProof.Messages";
}
