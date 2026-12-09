using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal static partial class MacWindow
{
    internal static bool CaptureSettingsInForeground( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var workspace = GetPointer( GetClass( "NSWorkspace" ), Selector( "sharedWorkspace" ) );
        var foreground = GetPointer( workspace, Selector( "frontmostApplication" ) );
        if ( GetInteger( foreground, Selector( "processIdentifier" ) ) == Environment.ProcessId )
        {
            return true;
        }

        var bundle = GetPointer( foreground, Selector( "bundleIdentifier" ) );
        var identifier = Marshal.PtrToStringUTF8( GetPointer( bundle, Selector( "UTF8String" ) ) );

        return identifier == "com.apple.systempreferences";
    }

    internal static async Task ActivateCaptureApplicationAsync( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var application = GetPointer( GetClass( "NSApplication" ), Selector( "sharedApplication" ) );
        Send( application, Selector( "activate" ) );
        var started = Stopwatch.GetTimestamp( );
        while ( GetBoolean( application, Selector( "isActive" ) ) == 0 )
        {
            if ( Stopwatch.GetElapsedTime( started ) >= TimeSpan.FromSeconds( CaptureActivation.TimeoutSeconds ) )
            {
                throw new InvalidOperationException( "The app could not become active for Screen Recording authorization." );
            }

            await Task.Delay( CaptureActivation.PollMilliseconds );
            Dispatcher.UIThread.VerifyAccess( );
        }
    }

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Send( nint receiver, nint selector );

    private static class CaptureActivation
    {
        internal const int TimeoutSeconds = 2;

        internal const int PollMilliseconds = 20;
    }
}
