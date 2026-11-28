using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using FakeInput;
using SharpMarker.Proofs.Spikes;
using Wayland;
using Wayland.SourceGenerator;

namespace SharpMarker.Proofs.Compositors;

/// <summary>KWin's private fake-input protocol, generated in C#, on one connection for motion, buttons and keys.</summary>
internal sealed class KwinInput : IDisposable, WlRegistry.IEvents
{
    internal const string Option = "--kwin-input";

    private const int ProtocolVersion = 6;

    private const uint LeftButton = 0x110;

    private const uint RightButton = 0x111;

    private const uint MiddleButton = 0x112;

    private const int MotionSteps = 8;

    private const int MotionStepMilliseconds = 12;

    private const uint ControlKey = 29;

    private const uint AltKey = 56;

    private readonly PrivateWayland _connection;

    private OrgKdeKwinFakeInput? _input;

    private double _x;

    private double _y;

    internal static int Run( string socket, bool keyboard = false )
    {
        using var input = new KwinInput( socket );
        Console.WriteLine( "ready" );
        while ( Console.ReadLine( ) is { } line )
        {
            if ( keyboard )
            {
                var parts = line.Split( ' ' );
                if ( parts[0] == "quit" )
                {
                    Console.WriteLine( "ack " + parts[^1] );

                    return 0;
                }

                var (code, _) = HoldKeyboard.KeyCode( parts[1] );
                input.Key( code, parts[0] == "down" );
                Console.WriteLine( "ack " + parts[^1] );
            }
            else
            {
                input.Execute( line );
            }
        }

        return 0;
    }

    private KwinInput( string socket )
    {
        _connection = new PrivateWayland( socket, this );
        _connection.Roundtrip( );
        Proof.Require( _input is not null, "KWin did not advertise fake-input v6; an EIS implementation is required." );
        _input!.Authenticate( "Wayscriber owned proof", "Input confined to a disposable compositor container" );
        _connection.Roundtrip( );
    }

    private void Execute( string line )
    {
        var parts = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
        if ( parts.Length == 0 )
        {
            return;
        }

        switch ( parts[0] )
        {
            case "sleep":
                Thread.Sleep( Number( parts[1] ) );

                break;
            case "barrier":
                _connection.Roundtrip( );
                Console.WriteLine( parts[1] + " " + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds( ) );

                break;
            case "move":
            case "warp":
                Move( Number( parts[1] ), Number( parts[2] ) );

                break;
            case "down":
            case "up":
                Button( parts.ElementAtOrDefault( 1 ), parts[0] == "down" );

                break;
            case "click":
                Move( Number( parts[1] ), Number( parts[2] ) );
                Button( parts.ElementAtOrDefault( 3 ), true );
                Thread.Sleep( MotionStepMilliseconds );
                Button( parts.ElementAtOrDefault( 3 ), false );

                break;
            case "path":
                Path( parts[1..] );

                break;
            case "mods":
                Key( ControlKey, parts[1] == "ctrl-alt" );
                Key( AltKey, parts[1] == "ctrl-alt" );

                break;
            case "scroll":
                _input!.Axis( 0, new WlFixed( 15 * Number( parts[1] ) ) );
                _connection.Roundtrip( );

                break;
            case "wtype":
                var arguments = JsonSerializer.Deserialize<string[]>( Convert.FromBase64String( parts[1] ) );
                if ( arguments is null )
                {
                    throw new ProofFailure( "The private keyboard command has no arguments." );
                }

                Wtype( arguments );

                break;
            default:
                throw new ProofFailure( "Unsupported KWin pointer command: " + line );
        }
    }

    private void Move( int x, int y )
    {
        var fromX = _x;
        var fromY = _y;
        for ( var step = 1; step <= MotionSteps; step++ )
        {
            _x = fromX + (x - fromX) * step / MotionSteps;
            _y = fromY + (y - fromY) * step / MotionSteps;
            _input!.PointerMotionAbsolute( new WlFixed( _x ), new WlFixed( _y ) );
            _connection.Roundtrip( );
            Thread.Sleep( MotionStepMilliseconds );
        }
    }

    private void Path( string[] points )
    {
        for ( var index = 0; index < points.Length; index++ )
        {
            var point = points[index].Split( ',' );
            Move( Number( point[0] ), Number( point[1] ) );
            if ( index == 0 )
            {
                Button( null, true );
            }
        }

        Button( null, false );
    }

    private void Button( string? name, bool down )
    {
        var code = name switch { "right" => RightButton, "middle" => MiddleButton, _ => LeftButton };
        _input!.Button( code, down ? 1u : 0u );
        _connection.Roundtrip( );
    }

    private void Key( uint code, bool down )
    {
        _input!.KeyboardKey( code, down ? 1u : 0u );
        _connection.Roundtrip( );
    }

    private void Wtype( string[] arguments )
    {
        for ( var index = 0; index < arguments.Length; index++ )
        {
            var argument = arguments[index];
            if ( argument is "-M" or "-m" )
            {
                Key( Modifier( arguments[++index] ), argument == "-M" );
            }
            else if ( argument == "-k" )
            {
                Keysym( KeysymFromName( arguments[++index], 0 ) );
            }
            else
            {
                foreach ( var rune in argument.EnumerateRunes( ) )
                {
                    Keysym( ( uint ) rune.Value );
                }
            }
        }
    }

    private static uint Modifier( string name ) => name switch
    {
        "ctrl" => ControlKey,
        "alt" => AltKey,
        "shift" => 42,
        "super" => 125,
        _ => throw new ProofFailure( "Unknown modifier: " + name )
    };

    private void Keysym( uint symbol )
    {
        Proof.Require( symbol != 0, "Unknown keysym." );
        _input!.KeyboardKeysym( symbol, 1 );
        _input.KeyboardKeysym( symbol, 0 );
        _connection.Roundtrip( );
    }

    private static int Number( string text ) => int.Parse( text, CultureInfo.InvariantCulture );

    void WlRegistry.IEvents.OnGlobal( uint name, string @interface, uint version )
    {
        if ( @interface == "org_kde_kwin_fake_input" && version >= ProtocolVersion )
        {
            _input = _connection.Registry.Bind( name, OrgKdeKwinFakeInput.BindFactory, ProtocolVersion );
        }
    }

    void WlRegistry.IEvents.OnGlobalRemove( uint name )
    {
    }

    public void Dispose( )
    {
        try
        {
            Button( null, false );
            Button( "right", false );
            Button( "middle", false );
            Key( ControlKey, false );
            Key( AltKey, false );
            _input?.Destroy( );
        }
        finally
        {
            _connection.Dispose( );
        }
    }

    [DllImport( "libxkbcommon.so.0", EntryPoint = "xkb_keysym_from_name" )]
    private static extern uint KeysymFromName( [MarshalAs( UnmanagedType.LPUTF8Str )] string name, uint flags );
}
