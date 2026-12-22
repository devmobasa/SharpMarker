using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class CheckpointSeatTests
{
    [Fact]
    public void MissingInitialMapShowsNoticeAndEscapeUsesFallback( )
    {
        using var versioned = NativeEnvironmentVariable.Set( "XKB_CONFIG_VERSIONED_EXTENSIONS_PATH", "" );
        using var unversioned = NativeEnvironmentVariable.Set( "XKB_CONFIG_UNVERSIONED_EXTENSIONS_PATH", "" );
        using var fixture = new Fixture( );
        fixture.Seat.Keyboard.OnKeymap( ( WlKeyboard.KeymapFormatEnum ) 0, PosixInterop.CreateMemFd( "invalid", 1 ), 1 );
        Assert.Contains( fixture.Events, input => input is InputNotice { Feedback: FixedWorkerNotice { Kind: WorkerNoticeId.KeyboardFallback } } );
        fixture.Seat.Keyboard.OnEnter( 1, fixture.Surface.Surface, ReadOnlySpan<int>.Empty );
        fixture.Seat.Keyboard.OnKey( 2, 0, 1, WlKeyboard.KeyStateEnum.Pressed );
        Assert.Equal( KeyCode.Escape, Assert.Single( fixture.Events.OfType<KeyEvent>( ) )
            .Key );
    }

    [Fact]
    public void RepeatedProtocolStateIsAPressedRepeatAndEnterCarriesHeldTab( )
    {
        using var fixture = new Fixture( );
        fixture.Connection.Display.Roundtrip( );
        fixture.Seat.Keyboard.OnEnter( 1, fixture.Surface.Surface, [15] );
        Assert.DoesNotContain( fixture.Events, input => input is KeyEvent { Key: KeyCode.Tab, Pressed: true } );
        fixture.Seat.Keyboard.OnKey( 2, 0, 106, ( WlKeyboard.KeyStateEnum ) 2 );
        Assert.Contains( fixture.Events, input => input is KeyEvent { Key: KeyCode.ArrowRight, Pressed: true, Repeat: true } );
    }

    [Fact]
    public void IntentionalDialogHideDoesNotPublishKeyboardFocusLoss( )
    {
        using var fixture = new Fixture( );
        fixture.Connection.Display.Roundtrip( );
        fixture.Seat.Keyboard.OnEnter( 1, fixture.Surface.Surface, ReadOnlySpan<int>.Empty );
        fixture.Surface.UnmapForDialog( );
        fixture.Seat.Keyboard.OnLeave( 2, fixture.Surface.Surface );
        Assert.DoesNotContain( fixture.Events, input => input is FocusChanged { Keyboard: true, Gained: false } );
    }

    [Fact]
    public void CompositionStillDeliversKeyReleaseAndEmptyDoneRestoresRawKeys( )
    {
        using var fixture = new Fixture( textInput: true );
        fixture.Connection.Display.Roundtrip( );
        fixture.Seat.Keyboard.OnEnter( 1, fixture.Surface.Surface, ReadOnlySpan<int>.Empty );
        fixture.Seat.Keyboard.EnableText( new( 100, 100, 101, 120 ) );
        fixture.Server.TextEnter( );
        fixture.Connection.Display.Roundtrip( );
        fixture.Server.Preedit( "界", 0, 3 );
        fixture.Server.TextDone( 1 );
        fixture.Connection.Display.Roundtrip( );
        fixture.Seat.Keyboard.OnKey( 2, 0, 15, WlKeyboard.KeyStateEnum.Released );
        Assert.Contains( fixture.Events, input => input is KeyEvent { Key: KeyCode.Tab, Pressed: false } );
        fixture.Server.TextDone( 1 );
        fixture.Connection.Display.Roundtrip( );
        fixture.Seat.Keyboard.OnKey( 3, 0, 1, WlKeyboard.KeyStateEnum.Pressed );
        Assert.Contains( fixture.Events, input => input is KeyEvent { Key: KeyCode.Escape, Pressed: true } );
    }

    [Fact]
    public void MissingXkbDataStillShowsANoticeAndDeliversRawEscape( )
    {
        using var root = NativeEnvironmentVariable.Set( "XKB_CONFIG_ROOT", "" );
        using var extra = NativeEnvironmentVariable.Set( "XKB_CONFIG_EXTRA_PATH", "" );
        using var versioned = NativeEnvironmentVariable.Set( "XKB_CONFIG_VERSIONED_EXTENSIONS_PATH", "" );
        using var unversioned = NativeEnvironmentVariable.Set( "XKB_CONFIG_UNVERSIONED_EXTENSIONS_PATH", "" );
        using var fixture = new Fixture( );
        fixture.Seat.Keyboard.OnKeymap( ( WlKeyboard.KeymapFormatEnum ) 0, PosixInterop.CreateMemFd( "invalid", 1 ), 1 );
        fixture.Seat.Keyboard.OnEnter( 1, fixture.Surface.Surface, ReadOnlySpan<int>.Empty );
        fixture.Seat.Keyboard.OnKey( 2, 0, 1, WlKeyboard.KeyStateEnum.Pressed );
        Assert.Contains( fixture.Events, input => input is InputNotice { Feedback: FixedWorkerNotice { Kind: WorkerNoticeId.KeyboardEmergencyKeys } } );
        Assert.Contains( fixture.Events, input => input is KeyEvent { Key: KeyCode.Escape, Pressed: true } );
    }

    [Fact]
    public void RepeatedHoverCursorDoesNotSendRepeatedProtocolRequests( )
    {
        using var fixture = new Fixture( cursor: true );
        fixture.Connection.Display.Roundtrip( );
        fixture.Seat.Mouse.OnEnter( 12, fixture.Surface.Surface, default, default );
        fixture.Seat.SetCursor( "text" );
        fixture.Seat.SetCursor( "text" );
        fixture.Connection.Display.Roundtrip( );
        Assert.Single( fixture.Server.Requests, request => request.EndsWith( "shape=9" ) );
        fixture.Seat.Mouse.OnLeave( 13, fixture.Surface.Surface );
        fixture.Seat.Mouse.OnEnter( 14, fixture.Surface.Surface, default, default );
        fixture.Connection.Display.Roundtrip( );
        Assert.Equal( 2, fixture.Server.Requests.Count( request => request.EndsWith( "shape=9" ) ) );
    }

    [Theory]
    [InlineData( 15, false )]
    [InlineData( 58, true )]
    public void HeldTabAtEnterUsesTheCompositorSymbolRatherThanPhysicalPosition( int held, bool expected )
    {
        using var fixture = new Fixture( );
        fixture.Connection.Display.Roundtrip( );
        var map = """
                  xkb_keymap {
                      xkb_keycodes { include "evdev+aliases(qwerty)" };
                      xkb_types { include "complete" };
                      xkb_compatibility { include "complete" };
                      xkb_symbols { include "pc+us+inet(evdev)" key <TAB> { [ a ] }; key <CAPS> { [ Tab ] }; };
                  };
                  """;

        using var verifiedMap = new KeyboardLayout( map );
        Assert.Equal( expected, verifiedMap.ResolveChord( ( uint ) held )
                                    .Key ==
                                KeyCode.Tab );

        var bytes = System.Text.Encoding.UTF8.GetBytes( map + '\0' );
        var fd = PosixInterop.CreateMemFd( "virtual-map", bytes.Length );
        using ( var borrowed = new Microsoft.Win32.SafeHandles.SafeFileHandle( fd, false ) )
        {
            RandomAccess.Write( borrowed, bytes, 0 );
        }

        fixture.Seat.Keyboard.OnKeymap( WlKeyboard.KeymapFormatEnum.XkbV1, fd, ( uint ) bytes.Length );
        fixture.Seat.Keyboard.OnEnter( 1, fixture.Surface.Surface, [held] );
        Assert.Equal( expected, Assert.Single( fixture.Events.OfType<HeldTabChanged>( ) )
            .Held );
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly FakeWaylandCompositor Server;

        private readonly NativeEnvironmentVariable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        internal readonly WaylandConnection Connection;

        internal readonly OverlaySurface Surface;

        internal readonly SeatInput Seat;

        internal readonly List<InputEvent> Events = [];

        internal Fixture( bool textInput = false, bool cursor = false )
        {
            Server = new( cursor ? [.. FakeWaylandCompositor.OverlayGlobals( ), new( 106, "wp_cursor_shape_manager_v1", 1 )] :
                textInput ? [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "zwp_text_input_manager_v3", 1 )] :
                FakeWaylandCompositor.OverlayGlobals( ) );

            WaylandConnection.TryCreate( NullLogger.Instance, Server.SocketPath, out var connection, out _ );
            Connection = connection!;
            Connection.Initialize( );
            Surface = new( Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
            Seat = new( Connection, Surface, Events.Add, _ => default, TimeProvider.System, NullLogger.Instance );
        }

        public void Dispose( )
        {
            Seat.Dispose( );
            Surface.Dispose( );
            Connection.Dispose( );
            _inherited.Dispose( );
            Server.Dispose( );
        }
    }
}
