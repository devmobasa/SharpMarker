using System.Runtime.InteropServices;

namespace SharpMarker.DesktopPreview;

internal static partial class MacWindow
{
    /// <summary>
    /// Tells whether AppKit is quitting the app for a logout, restart or shutdown. Avalonia 12.1.4 makes the same check but keeps its
    /// flag internal. The answer is only meaningful during a shutdown request, while AppKit is handling its quit Apple event.
    /// </summary>
    internal static bool IsSystemShutdown( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            return false;
        }

        var manager = GetPointer( GetClass( "NSAppleEventManager" ), Selector( "sharedAppleEventManager" ) );
        var current = GetPointer( manager, Selector( "currentAppleEvent" ) );
        if ( current == 0 || !IsQuitEvent( current ) )
        {
            return false;
        }

        var reason = QuitReason( current );

        return reason is LogOutReason or ReallyLogOutReason or ShowRestartDialogReason or RestartReason or ShowShutdownDialogReason or ShutDownReason;
    }

    private static bool IsQuitEvent( nint appleEvent ) =>
        GetCode( appleEvent, Selector( "eventClass" ) ) == CoreEventClass && GetCode( appleEvent, Selector( "eventID" ) ) == QuitApplicationEvent;

    private static uint QuitReason( nint appleEvent )
    {
        var reason = GetDescriptor( appleEvent, Selector( "paramDescriptorForKeyword:" ), QuitReasonKeyword );
        if ( reason == 0 )
        {
            reason = GetDescriptor( appleEvent, Selector( "attributeDescriptorForKeyword:" ), QuitReasonKeyword );
        }

        if ( reason == 0 )
        {
            return 0;
        }

        var code = GetCode( reason, Selector( "enumCodeValue" ) );
        if ( code == 0 )
        {
            code = GetCode( reason, Selector( "typeCodeValue" ) );
        }

        return code;
    }

    // Four-character Apple event codes from AppleEvents.h and AERegistry.h.
    private const uint CoreEventClass = 0x61657674;

    private const uint QuitApplicationEvent = 0x71756974;

    private const uint QuitReasonKeyword = 0x7768793F;

    private const uint LogOutReason = 0x6C6F676F;

    private const uint ReallyLogOutReason = 0x726C676F;

    private const uint ShowRestartDialogReason = 0x72727374;

    private const uint RestartReason = 0x72657374;

    private const uint ShowShutdownDialogReason = 0x7273646E;

    private const uint ShutDownReason = 0x73687574;

    [LibraryImport( ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetClass( string name );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial uint GetCode( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetDescriptor( nint receiver, nint selector, uint keyword );
}
