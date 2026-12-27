using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Wayscriber.App.Mac;

internal static partial class MacWindow
{
    /// <summary>The platform handle descriptor of a CoreGraphics display.</summary>
    internal const string NativeDisplayHandle = "CGDirectDisplayID";

    // AppKit handles are borrowed from Avalonia. All messages run on the UI thread; this host never retains or releases them.
    internal static void Configure( Window window, bool panel, bool passThrough )
    {
        var native = NativeWindow( window );
        SetInteger( native, Selector( "setLevel:" ), WindowLevel( StatusWindowLevelKey ) + (panel ? PanelLevelOffset : 0) );
        SetInteger( native, Selector( "setCollectionBehavior:" ), ( nint ) CollectionBehavior );
        SetBoolean( native, Selector( "setIgnoresMouseEvents:" ), passThrough ? ( byte ) 1 : ( byte ) 0 );
        if ( GetInteger( native, Selector( "level" ) ) != WindowLevel( StatusWindowLevelKey ) + (panel ? PanelLevelOffset : 0) ||
             GetInteger( native, Selector( "collectionBehavior" ) ) != ( nint ) CollectionBehavior ||
             GetBoolean( native, Selector( "ignoresMouseEvents" ) ) != (passThrough ? 1 : 0) )
        {
            throw new InvalidOperationException( "AppKit did not retain the requested window level, collection flags or input mode." );
        }

        if ( !panel )
        {
            SetBoolean( native, Selector( "setHasShadow:" ), 0 );
        }

        if ( passThrough )
        {
            var isKeyWindow = GetBoolean( native, Selector( "isKeyWindow" ) ) != 0;
            RelinquishKeyboard( isKeyWindow, selector => SetInteger( native, Selector( selector ), 0 ) );
        }
    }

    // orderOut lets AppKit choose the next key window; orderFront restores ink without making it key or activating the app.
    internal static void RelinquishKeyboard( bool isKeyWindow, Action<string> order )
    {
        if ( !isKeyWindow )
        {
            return;
        }

        order( "orderOut:" );
        order( "orderFront:" );
    }

    internal static void SetPanelDialogMode( Window window, bool active )
    {
        if ( TryNativeWindow( window ) is not { } native )
        {
            return;
        }

        var level = active ? NormalWindowLevel : WindowLevel( StatusWindowLevelKey ) + PanelLevelOffset;
        SetInteger( native, Selector( "setLevel:" ), level );
    }

    private static nint? TryNativeWindow( Window window )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var handle = window.TryGetPlatformHandle( ) as IMacOSTopLevelPlatformHandle;

        return handle is { NSWindow: not 0 } ? handle.NSWindow : null;
    }

    private static nint NativeWindow( Window window )
    {
        var native = TryNativeWindow( window );
        if ( native is null )
        {
            throw new InvalidOperationException( "Avalonia did not expose an NSWindow handle." );
        }

        return native.Value;
    }

    internal static bool IsBuiltIn( Screen screen )
    {
        var handle = screen.TryGetPlatformHandle( );

        return handle is { HandleDescriptor: NativeDisplayHandle } && DisplayIsBuiltIn( ( uint ) handle.Handle ) != 0;
    }

    private static nint Selector( string name ) => RegisterSelector( name );

    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    private const int StatusWindowLevelKey = 9;

    private const int NormalWindowLevel = 0;

    private const int PanelLevelOffset = 1;

    private const ulong CanJoinAllSpaces = 1UL << 0;

    private const ulong Stationary = 1UL << 4;

    private const ulong IgnoresCycle = 1UL << 6;

    private const ulong FullScreenAuxiliary = 1UL << 8;

    private const ulong CanJoinAllApplications = 1UL << 18;

    private const ulong CollectionBehavior = CanJoinAllSpaces | CanJoinAllApplications | FullScreenAuxiliary | Stationary | IgnoresCycle;

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct NativeRectangle( double X, double Y, double Width, double Height );

    [LibraryImport( ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint RegisterSelector( string name );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetPointer( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetInteger( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial byte GetBoolean( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial NativeRectangle GetRectangle( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetRectangle( nint receiver, nint selector, NativeRectangle rectangle, byte display );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetInteger( nint receiver, nint selector, nint value );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetBoolean( nint receiver, nint selector, byte value );

    [LibraryImport( CoreGraphics, EntryPoint = "CGWindowLevelForKey" )]
    private static partial int WindowLevel( int key );

    [LibraryImport( CoreGraphics, EntryPoint = "CGDisplayIsBuiltin" )]
    private static partial uint DisplayIsBuiltIn( uint display );
}
