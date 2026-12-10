using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed unsafe partial class MacDrawingShortcut : IPreviewShortcutRegistration
{
    private static uint _nextId;

    private readonly PreviewShortcut _gesture;

    private readonly PreviewShortcutDelivery _delivery;

    private GCHandle _context;

    private nint _handler;

    private nint _hotKey;

    private bool _disposed;

    private MacDrawingShortcut( PreviewShortcut gesture, Action toggle, Action? release )
    {
        _gesture = gesture;
        _delivery = new( toggle, action => Dispatcher.UIThread.Post( action ), release );
        Id = checked(++_nextId);
    }

    internal uint Id { get; }

    internal string DisplayGesture => _gesture.Display;

    internal static MacDrawingShortcut? TryRegister( Action toggle, out int status ) => TryRegister( PreviewShortcut.Default, toggle, out status );

    internal static MacDrawingShortcut? TryRegister( PreviewShortcut gesture, Action toggle, out int status, Action? release = null )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( !gesture.IsValid )
        {
            throw new ArgumentException( "Use a letter with Control or Command, optionally Shift and Option.", nameof( gesture ) );
        }

        var shortcut = new MacDrawingShortcut( gesture, toggle, release );
        status = shortcut.Register( );
        if ( status != 0 )
        {
            shortcut.Dispose( );

            return null;
        }

        return shortcut;
    }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        _delivery.Dispose( );
        if ( _hotKey != 0 )
        {
            LogFailure( "UnregisterEventHotKey", UnregisterEventHotKey( _hotKey ) );
            _hotKey = 0;
        }

        if ( _handler != 0 )
        {
            var status = RemoveEventHandler( _handler );
            if ( status != 0 )
            {
                // Retain the callback context if Carbon could still call it.
                LogFailure( "RemoveEventHandler", status );

                return;
            }

            _handler = 0;
        }

        if ( _context.IsAllocated )
        {
            _context.Free( );
        }
    }

    private int Register( )
    {
        _context = GCHandle.Alloc( this );
        // Receive hotkeys before Cocoa routes events to the currently active window/application.
        var target = GetEventDispatcherTarget( );
        var events = stackalloc EventType[2];
        events[0] = new( KeyboardEventClass, HotKeyPressed );
        events[1] = new( KeyboardEventClass, HotKeyReleased );
        var status = InstallEventHandler( target, &ReceiveEvent, 2, events, GCHandle.ToIntPtr( _context ), out _handler );
        if ( status != 0 )
        {
            return status;
        }

        return RegisterEventHotKey( _gesture.NativeKeyCode, _gesture.NativeModifiers, new( ShortcutSignature, Id ), target, ExclusiveHotKey, out _hotKey );
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static int ReceiveEvent( nint nextHandler, nint nativeEvent, nint context )
    {
        try
        {
            var status = GetEventParameter( nativeEvent, DirectObjectParameter, HotKeyIdType, 0, ( nuint ) sizeof( HotKeyId ), 0, out var id );
            var shortcut = ( MacDrawingShortcut ) GCHandle.FromIntPtr( context ).Target!;
            if ( status != 0 || id != new HotKeyId( ShortcutSignature, shortcut.Id ) )
            {
                return CallNextEventHandler( nextHandler, nativeEvent );
            }

            var pressed = GetEventKind( nativeEvent ) == HotKeyPressed;
            shortcut._delivery.Post( pressed );

            return 0;
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( $"Global drawing shortcut event failed: {error}" );

            return EventNotHandled;
        }
    }

    public void ResetHeld( ) => _delivery.Reset( );

    public void ResetForLifecycle( )
    {
        Dispatcher.UIThread.VerifyAccess( );

        var held = GetKeyState( KeyState.CombinedSession, checked(( ushort ) _gesture.NativeKeyCode) ) != 0;
        _delivery.ResetForLifecycle( IsChordHeld( _gesture, held, GetFlagsState( KeyState.CombinedSession ) ) );
    }

    internal static bool IsChordHeld( PreviewShortcut gesture, bool keyDown, ulong flags ) => keyDown && gesture.HasEventModifiers( flags );

    private void LogFailure( string operation, int status )
    {
        if ( status != 0 )
        {
            Console.Error.WriteLine( $"Global {DisplayGesture}: {operation} failed (OSStatus {status})." );
        }
    }

    // Carbon definitions from the macOS SDK's HIToolbox CarbonEvents/Core and Events headers.
    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

    private const uint KeyboardEventClass = 0x6b657962;

    private const uint HotKeyPressed = 5;

    private const uint HotKeyReleased = 6;

    private const uint DirectObjectParameter = 0x2d2d2d2d;

    private const uint HotKeyIdType = 0x686b6964;

    private const uint ShortcutSignature = 0x534d5056;

    private const uint ExclusiveHotKey = 1;

    private const int EventNotHandled = -9874;

    private static class KeyState
    {
        internal const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        internal const int CombinedSession = 0;
    }

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct EventType( uint Class, uint Kind );

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct HotKeyId( uint Signature, uint Id );

    [LibraryImport( Carbon )]
    private static partial nint GetEventDispatcherTarget( );

    [LibraryImport( Carbon )]
    private static partial int InstallEventHandler( nint target, delegate* unmanaged[Cdecl]< nint, nint, nint, int > callback,
        nuint count, EventType* events, nint context, out nint handler );

    [LibraryImport( Carbon )]
    private static partial int RemoveEventHandler( nint handler );

    [LibraryImport( Carbon )]
    private static partial int RegisterEventHotKey( uint keyCode, uint modifiers, HotKeyId id, nint target, uint options, out nint hotKey );

    [LibraryImport( Carbon )]
    private static partial int UnregisterEventHotKey( nint hotKey );

    [LibraryImport( Carbon )]
    private static partial uint GetEventKind( nint nativeEvent );

    [LibraryImport( Carbon )]
    private static partial int GetEventParameter( nint nativeEvent, uint name, uint type, nint actualType, nuint size, nint actualSize, out HotKeyId id );

    [LibraryImport( Carbon )]
    private static partial int CallNextEventHandler( nint handler, nint nativeEvent );

    [LibraryImport( KeyState.CoreGraphics, EntryPoint = "CGEventSourceKeyState" )]
    private static partial byte GetKeyState( int source, ushort keyCode );

    [LibraryImport( KeyState.CoreGraphics, EntryPoint = "CGEventSourceFlagsState" )]
    private static partial ulong GetFlagsState( int source );
}
