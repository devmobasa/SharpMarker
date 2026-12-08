using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal static partial class MacWindow
{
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
