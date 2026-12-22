using System.Text;
using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// Dead keys of a US international keyboard typed into a text box. The Compose table is a file that the test names, so neither the locale
/// of the machine nor its user's own table takes part.
/// </summary>
[Collection( "Native environment" )]
public sealed class ComposeTypingTests
{
    private const uint Quote = 40;

    private const uint E = 18;

    private const uint U = 22;

    private const uint B = 48;

    private const uint Shift = 1;

    private const uint Ctrl = 4;

    [Fact]
    public void ADeadKeyJoinsTheLetterAfterIt( )
    {
        using var f = new Fixture( );
        f.Press( Quote );
        Assert.Equal( "", f.Typed );

        f.Press( E );
        Assert.Equal( "é", f.Typed );

        // The table's longer sequence: two dead keys and a letter, with Shift pressed and released between them.
        f.Press( Quote, Shift );
        f.Press( Quote );
        f.Press( U );
        Assert.Equal( "éǘ", f.Typed );

        f.Press( E );
        Assert.Equal( "éǘe", f.Typed );
    }

    [Fact]
    public void AKeyThatNoSequenceContinuesTypesItself( )
    {
        using var f = new Fixture( );
        f.Press( Quote );
        f.Press( B );
        f.Press( E );

        Assert.Equal( "be", f.Typed );
    }

    /// <summary>A letter that ends a sequence is no shortcut, while a real shortcut drops the sequence and still runs.</summary>
    [Fact]
    public void OnlyKeysWithCtrlAreShortcutsInsideASequence( )
    {
        using var f = new Fixture( );
        f.Press( Quote );
        f.Press( E );
        Assert.Equal( KeyCode.None, f.LastPress.Key );

        f.Press( Quote );
        f.Press( E, Ctrl );
        Assert.Equal( (KeyCode.E, Modifiers.Ctrl), (f.LastPress.Key, f.LastPress.Mods) );

        f.Press( E );
        Assert.Equal( "ée", f.Typed );
    }

    [Fact]
    public void ARepeatNeitherAdvancesASequenceNorTypesInsideOne( )
    {
        using var f = new Fixture( );
        f.Seat.Keyboard.OnRepeatInfo( 25, 100 );
        f.Press( Quote );
        f.Wait( );
        f.Seat.Keyboard.OnKey( 3, 0, Quote, WlKeyboard.KeyStateEnum.Repeated );
        f.Hold( E );
        Assert.Equal( "é", f.Typed );

        // the key's own letter, from the overlay's repeat timer and from a compositor that repeats keys itself
        f.Wait( );
        Assert.Equal( "ée", f.Typed );

        f.Seat.Keyboard.OnKey( 4, 0, E, WlKeyboard.KeyStateEnum.Repeated );
        Assert.Equal( "éee", f.Typed );

        f.Seat.Keyboard.OnKey( 5, 0, E, WlKeyboard.KeyStateEnum.Released );
        Assert.All( f.Events.OfType<KeyEvent>( ), key => Assert.NotEqual( KeyCode.E, key.Key ) );
    }

    [Theory]
    [InlineData( "leave" )]
    [InlineData( "field" )]
    [InlineData( "keymap" )]
    [InlineData( "commit" )]
    [InlineData( "preedit" )]
    public void AnUnfinishedSequenceEndsWithWhatItWasTypedInto( string cause )
    {
        using var f = new Fixture( );
        f.Press( Quote );
        f.Interrupt( cause );
        f.Press( E );

        Assert.Equal( cause == "commit" ? "字e" : "e", f.Typed );
    }

    [Fact]
    public void KeysPressedWhileAnInputMethodComposesStartNoSequence( )
    {
        using var f = new Fixture( );
        f.Preedit( "zhong" );
        f.Press( Quote );
        f.Press( E );
        Assert.Equal( "", f.Typed );

        f.Preedit( "" );
        f.Press( E );
        Assert.Equal( "e", f.Typed );
    }

    [Fact]
    public void OutsideATextFieldEveryKeyKeepsItsShortcut( )
    {
        using var f = new Fixture( );
        f.Deliver = f.Events.Add;
        f.Seat.Keyboard.EnableText( null );
        f.Press( Quote );
        f.Press( E );

        Assert.Equal( (KeyCode.E, "e"), (f.LastPress.Key, f.LastPress.Text) );
    }

    /// <summary>Where the system has no Compose tables the letter after a dead key is typed plain, as every key is.</summary>
    [Fact]
    public void WithoutATableKeysTypeThemselves( )
    {
        var home = Directory.CreateTempSubdirectory( "compose-none-" );
        using var userHome = NativeEnvironmentVariable.Set( "HOME", home.FullName );
        using var configuration = NativeEnvironmentVariable.Set( "XDG_CONFIG_HOME", home.FullName );
        using var locales = NativeEnvironmentVariable.Set( "XLOCALEDIR", home.FullName );
        using ( var f = new Fixture( table: false ) )
        {
            f.Press( Quote );
            f.Press( E );
            Assert.Equal( "e", f.Typed );
        }

        home.Delete( recursive: true );
    }

    private sealed class Fixture : IDisposable
    {
        private const string Table = """
                                     <dead_acute> <e> : "é" eacute
                                     <dead_diaeresis> <dead_acute> <u> : "ǘ" U01D8
                                     """;

        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "compose-typing-" );

        private readonly FakeWaylandCompositor _server = new( [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "zwp_text_input_manager_v3", 1 )] );

        private readonly NativeEnvironmentVariable _socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        private readonly NativeEnvironmentVariable _table;

        private readonly ManualTimeProvider _clock = new( );

        private readonly WaylandConnection _connection;

        private readonly OverlaySurface _surface;

        private readonly Scenario _scenario = Scenario.Start( );

        internal Fixture( bool table = true )
        {
            var path = Path.Join( _directory.FullName, "Compose" );
            if ( table )
            {
                File.WriteAllText( path, Table );
            }

            _table = NativeEnvironmentVariable.Set( "XCOMPOSEFILE", path );
            WaylandConnection.TryCreate( NullLogger.Instance, _server.SocketPath, out var connection, out _ );
            _connection = connection!;
            _connection.Initialize( );
            _surface = new( _connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
            Deliver = SendToTextBox;
            Seat = new( _connection, _surface, input => Deliver( input ), _ => default, _clock, NullLogger.Instance );
            _connection.Display.Roundtrip( );
            LoadKeymap( );

            // text box
            _scenario
                .Command( CommandNames.EnterTextMode )
                .Press( 200, 200 )
                .Release( );

            Seat.Keyboard.OnEnter( 1, _surface.Surface, ReadOnlySpan<int>.Empty );
            FollowTextBox( );
            _server.TextEnter( );
            _connection.Display.Roundtrip( );
        }

        internal SeatInput Seat { get; }

        internal List<InputEvent> Events { get; } = [];

        internal Action<InputEvent> Deliver { get; set; }

        internal string Typed => _scenario.App.Router.TextInput!.Text;

        internal KeyEvent LastPress => Events
            .OfType<KeyEvent>( )
            .Last( key => key.Pressed );

        internal void Press( uint key, uint modifiers = 0 )
        {
            Seat.Keyboard.OnModifiers( 1, modifiers, 0, 0, 0 );
            Hold( key );
            Seat.Keyboard.OnKey( 3, 0, key, WlKeyboard.KeyStateEnum.Released );
            Seat.Keyboard.OnModifiers( 4, 0, 0, 0, 0 );
        }

        internal void Hold( uint key ) => Seat.Keyboard.OnKey( 2, 0, key, WlKeyboard.KeyStateEnum.Pressed );

        internal void Wait( )
        {
            _clock.Advance( TimeSpan.FromSeconds( 1 ) );
            Seat.Keyboard.Tick( );
        }

        internal void Preedit( string text )
        {
            _server.Preedit( text, 0, Encoding.UTF8.GetByteCount( text ) );
            FinishBatch( );
        }

        internal void Interrupt( string cause )
        {
            switch ( cause )
            {
                case "leave":
                    Seat.Keyboard.OnLeave( 5, _surface.Surface );
                    Seat.Keyboard.OnEnter( 6, _surface.Surface, ReadOnlySpan<int>.Empty );

                    break;
                case "field":
                    Seat.Keyboard.EnableText( null );
                    FollowTextBox( );

                    break;
                case "keymap":
                    LoadKeymap( );

                    break;
                case "commit":
                    _server.CommitText( "字" );
                    FinishBatch( );

                    break;
                case "preedit":
                    Preedit( "zhong" );
                    Preedit( "" );

                    break;
            }
        }

        private void FinishBatch( )
        {
            _server.TextDone( ( uint ) _server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
            _connection.Display.Roundtrip( );
        }

        private void SendToTextBox( InputEvent input )
        {
            Events.Add( input );
            if ( input is KeyEvent or TextCommit or TextPreedit )
            {
                _scenario.Send( input );
                FollowTextBox( );
            }
        }

        private void FollowTextBox( )
        {
            var text = _scenario.App.Router.TextInput!;
            Seat.Keyboard.EnableText( text.CursorRect, text.Text, text.Caret, text.Anchor );
        }

        private void LoadKeymap( )
        {
            var path = Path.Join( _directory.FullName, "keymap" );
            File.WriteAllText( path, KeyboardLayoutContractTests.Map( "us(intl)" ) );

            var keymap = File.OpenHandle( path );
            var descriptor = ( int ) keymap.DangerousGetHandle( );
            keymap.SetHandleAsInvalid( ); // The keyboard owns the descriptor from here.
            Seat.Keyboard.OnKeymap( WlKeyboard.KeymapFormatEnum.XkbV1, descriptor, ( uint ) new FileInfo( path ).Length );
        }

        public void Dispose( )
        {
            Seat.Dispose( );
            _surface.Dispose( );
            _connection.Dispose( );
            _table.Dispose( );
            _socket.Dispose( );
            _server.Dispose( );
            _directory.Delete( recursive: true );
        }
    }
}
