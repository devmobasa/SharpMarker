using System.Runtime.InteropServices;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class CarbonShortcutTests
{
    [AvaloniaFact]
    public void NativeShortcutFiltersEventsIgnoresRepeatAndReleasesItsRegistration( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "Requires the native macOS Carbon event target." );
        }

        var toggles = 0;
        using var shortcut = MacDrawingShortcut.TryRegister( ( ) => toggles++, out var status );
        Assert.Equal( 0, status );
        Assert.NotNull( shortcut );
        AssertControlOptionWIsReserved( );
        using var duplicate = MacDrawingShortcut.TryRegister( ( ) => toggles++, out status );
        Assert.NotEqual( 0, status );
        Assert.Null( duplicate );
        SendEvent( 5, new( 0x534d5056, shortcut.Id ) );
        SendEvent( 5, new( 0x534d5056, shortcut.Id ) );
        SendEvent( 6, new( 0x534d5056, shortcut.Id ) );
        Assert.Equal( 0, toggles );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 1, toggles );
        SendEvent( 5, new( 0x534d5056, shortcut.Id ) );
        SendEvent( 6, new( 0x534d5056, shortcut.Id ) );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 2, toggles );
        SendEvent( 5, new( 0x534d5056, uint.MaxValue ) );
        SendEvent( 5, new( 0x54455354, 1 ) );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 2, toggles );
        SendEvent( 5, new( 0x534d5056, shortcut.Id ) );
        shortcut.Dispose( );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 2, toggles );
        using var replacement = MacDrawingShortcut.TryRegister( ( ) => toggles++, out status );
        Assert.Equal( 0, status );
        Assert.NotNull( replacement );
        SendEvent( 5, new( 0x534d5056, replacement.Id ) );
        SendEvent( 6, new( 0x534d5056, replacement.Id ) );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 3, toggles );
    }

    [AvaloniaFact]
    public void TwoRegistrationsRouteOnlyTheirOwnEventsDuringShortcutReplacement( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "Requires the native macOS Carbon event target." );
        }

        var firstToggles = 0;
        var secondToggles = 0;
        using var first = MacDrawingShortcut.TryRegister( ( ) => firstToggles++, out var status );
        Assert.Equal( 0, status );
        Assert.NotNull( first );
        var gesture = new PreviewShortcut( Avalonia.Input.Key.D, Avalonia.Input.KeyModifiers.Meta | Avalonia.Input.KeyModifiers.Shift );
        using var second = MacDrawingShortcut.TryRegister( gesture, ( ) => secondToggles++, out status );
        Assert.Equal( 0, status );
        Assert.NotNull( second );
        Assert.NotEqual( first.Id, second.Id );
        SendEvent( 5, new( 0x534d5056, first.Id ) );
        SendEvent( 6, new( 0x534d5056, first.Id ) );
        SendEvent( 5, new( 0x534d5056, second.Id ) );
        SendEvent( 6, new( 0x534d5056, second.Id ) );
        Dispatcher.UIThread.RunJobs( );
        Assert.Equal( 1, firstToggles );
        Assert.Equal( 1, secondToggles );
    }

    private static void AssertControlOptionWIsReserved( )
    {
        var status = RegisterEventHotKey( 0x0d, (1u << 12) | (1u << 11), new( 0x54455354, 2 ), GetEventDispatcherTarget( ), 1, out var hotKey );
        try
        {
            Assert.NotEqual( 0, status );
        }
        finally
        {
            if ( hotKey != 0 )
            {
                UnregisterEventHotKey( hotKey );
            }
        }
    }

    private static void SendEvent( uint kind, HotKeyId id )
    {
        Assert.Equal( 0, CreateEvent( 0, 0x6b657962, kind, 0, 0, out var nativeEvent ) );
        try
        {
            Assert.Equal( 0, SetEventParameter( nativeEvent, 0x2d2d2d2d, 0x686b6964, ( nuint ) Marshal.SizeOf<HotKeyId>( ), in id ) );
            SendEventToEventTargetWithOptions( nativeEvent, GetEventDispatcherTarget( ), 1 );
        }
        finally
        {
            ReleaseEvent( nativeEvent );
        }
    }

    private const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct HotKeyId( uint Signature, uint Id );

    [LibraryImport( Carbon )]
    private static partial int CreateEvent( nint allocator, uint eventClass, uint kind, double time, uint flags, out nint nativeEvent );

    [LibraryImport( Carbon )]
    private static partial int SetEventParameter( nint nativeEvent, uint name, uint type, nuint size, in HotKeyId id );

    [LibraryImport( Carbon )]
    private static partial int SendEventToEventTargetWithOptions( nint nativeEvent, nint target, uint options );

    [LibraryImport( Carbon )]
    private static partial nint GetEventDispatcherTarget( );

    [LibraryImport( Carbon )]
    private static partial int RegisterEventHotKey( uint keyCode, uint modifiers, HotKeyId id, nint target, uint options, out nint hotKey );

    [LibraryImport( Carbon )]
    private static partial int UnregisterEventHotKey( nint hotKey );

    [LibraryImport( Carbon )]
    private static partial void ReleaseEvent( nint nativeEvent );
}
