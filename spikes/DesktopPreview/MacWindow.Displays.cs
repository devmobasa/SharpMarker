using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal static partial class MacWindow
{
    internal static double BackingScale( nint displayId )
    {
        var screen = FindScreen( displayId );

        return screen == 0 ? 0 : GetDouble( screen, Selector( "backingScaleFactor" ) );
    }

    internal static void Place( Window window, PreviewDisplay display )
    {
        var screen = FindScreen( display.Id );
        if ( screen == 0 )
        {
            return;
        }

        var native = NativeWindow( window );
        var frame = GetRectangle( screen, Selector( "frame" ) );

        // Avalonia translates the desktop origin; AppKit owns the final frame and backing conversion.
        window.Position = display.Bounds.Position;
        window.Width = frame.Width;
        window.Height = frame.Height;
        SetRectangle( native, Selector( "setFrame:display:" ), frame, 1 );
    }

    internal static bool IsValid( Window window, PreviewDisplay display )
    {
        var screen = FindScreen( display.Id );
        if ( screen == 0 )
        {
            ReportMissingScreen( display );

            return false;
        }

        var native = NativeWindow( window );
        var frame = GetRectangle( screen, Selector( "frame" ) );
        var currentScreen = GetPointer( native, Selector( "screen" ) );

        var geometry = new PreviewWindowGeometry( currentScreen == 0 ? 0 : DisplayId( currentScreen ), AsRect( frame ),
            AsRect( GetRectangle( native, Selector( "frame" ) ) ), window.ClientSize, window.Position,
            window.RenderScaling, currentScreen == 0 ? 0 : GetDouble( currentScreen, Selector( "backingScaleFactor" ) ) );
        var differences = geometry.FindDifferences( display );
        if ( differences.Count > 0 )
        {
            Console.Error.WriteLine( $"{ValidationDiagnostic} (selected ID {display.Id}): {string.Join( "; ", differences )}" );
        }

        return differences.Count == 0;
    }

    private static Rect AsRect( NativeRectangle frame ) => new( frame.X, frame.Y, frame.Width, frame.Height );

    private static void ReportMissingScreen( PreviewDisplay display ) =>
        Console.Error.WriteLine( $"{ValidationDiagnostic}: display ID: expected {display.Id}, actual unavailable (NSScreen missing)." );

    private const string ValidationDiagnostic = "Mac display readiness validation failed";

    private static nint FindScreen( nint displayId )
    {
        Dispatcher.UIThread.VerifyAccess( );
        var screens = GetPointer( GetClass( "NSScreen" ), Selector( "screens" ) );
        var count = GetInteger( screens, Selector( "count" ) );
        for ( nint index = 0; index < count; index++ )
        {
            var screen = GetObject( screens, Selector( "objectAtIndex:" ), index );
            if ( DisplayId( screen ) == displayId )
            {
                return screen;
            }
        }

        return 0;
    }

    private static nint DisplayId( nint screen )
    {
        var description = GetPointer( screen, Selector( "deviceDescription" ) );
        var key = GetString( GetClass( "NSString" ), Selector( "stringWithUTF8String:" ), "NSScreenNumber" );
        var number = GetObject( description, Selector( "objectForKey:" ), key );

        return ( nint ) GetUnsigned( number, Selector( "unsignedIntValue" ) );
    }

    /// <summary>A method that returns a 32-bit unsigned value: only the low half of the return register is defined.</summary>
    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial uint GetUnsigned( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetObject( nint receiver, nint selector, nint argument );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetString( nint receiver, nint selector, string argument );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial double GetDouble( nint receiver, nint selector );
}
