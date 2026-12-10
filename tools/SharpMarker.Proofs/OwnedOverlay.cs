using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>
/// An owned headless compositor for one proof: a long-lived virtual keyboard and pointer on its TEST output, the applications the
/// proof launches, and the helpers its steps use. Nothing here connects to the owner's desktop or bus.
/// </summary>
internal sealed partial class OwnedOverlay : IAsyncDisposable
{
    private static readonly JsonSerializerOptions IndentedEvidence = new( ) { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly Process _pointer;

    private int _barrier;

    private OverlayApp? _application;

    private OwnedOverlay( ProofOptions options, IOwnedCompositor nested, Process pointer, int width, int height )
    {
        Options = options;
        Nested = nested;
        _pointer = pointer;
        Width = width;
        Height = height;
    }

    public ProofOptions Options { get; }

    public IOwnedCompositor Nested { get; }

    public string TestOutput => Options.Compositor switch
    {
        Compositors.ContainerCompositor.Sway => "HEADLESS-1",
        Compositors.ContainerCompositor.Kwin => "Virtual-0",
        _ => "TEST"
    };

    public string SecondOutput => Options.Compositor switch
    {
        Compositors.ContainerCompositor.Sway => "HEADLESS-2",
        Compositors.ContainerCompositor.Kwin => "Virtual-1",
        _ => "SECOND"
    };

    /// <summary>The TEST output's size in pixels, the space pointer scripts use.</summary>
    public int Width { get; }

    public int Height { get; }

    public string Output => Options.Output;

    public IReadOnlyDictionary<string, string> Environment => Nested.Environment;

    /// <summary>Starts the compositor, a virtual keyboard that keeps one keymap and a pointer that reports barriers.</summary>
    public static async Task<OwnedOverlay> Start( ProofOptions options, int width, int height, double scale = 1, bool halfPixel = false,
        CancellationToken cancellation = default, int transform = 0, string? classicConfiguration = null )
    {
        Directory.CreateDirectory( options.Output );
        var pointer = await HelperBuilder
            .Build( options.Root, Path.Combine( options.Output, ToolingTokens.PathNames.Input ), HelperKind.Pointer, cancellation )
            .ConfigureAwait( false );

        IOwnedCompositor nested = options.Compositor == "hyprland"
            ? new NestedCompositor( options.Output, Inherited( ), width, height, scale, options.Aquamarine, halfPixel, transform: transform )
            : new Compositors.ContainerCompositor( options, Inherited( ) );

        try
        {
            if ( nested is NestedCompositor hyprland )
            {
                await hyprland
                    .Start( cancellation: cancellation, classicConfiguration: classicConfiguration )
                    .ConfigureAwait( false );
            }
            else if ( nested is Compositors.ContainerCompositor container )
            {
                await container.Start( width, height, scale, cancellation ).ConfigureAwait( false );
            }

            Compositors.OwnedSessionGuard.RequirePrivate( nested.Root, nested.Environment );

            // A long-lived virtual keyboard keeps one keymap, so later wtype keys are not dropped by keymap changes.
            if ( options.Compositor != Compositors.ContainerCompositor.Kwin )
            {
                nested.Spawn( [WidgetCommands.Wtype, WidgetCommands.S, WidgetCommands.Value600000], "keyboard" );
            }

            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );

            IReadOnlyList<string> pointerCommand = [
                pointer, width.ToString( CultureInfo.InvariantCulture ), height.ToString( CultureInfo.InvariantCulture ),
                options.Compositor == Compositors.ContainerCompositor.Sway ? "HEADLESS-1" : ToolingTokens.WidgetCommands.TEST
            ];

            if ( options.Compositor == Compositors.ContainerCompositor.Kwin )
            {
                pointerCommand = [options.Dotnet, typeof( Program ).Assembly.Location, Compositors.KwinInput.Option,
                    Path.Combine( nested.Environment["XDG_RUNTIME_DIR"], nested.Environment["WAYLAND_DISPLAY"] )];
            }

            var device = nested.Spawn( pointerCommand, "pointer", input: true );

            return new( options, nested, device, width, height );
        }
        catch
        {
            nested.Dispose( );

            throw;
        }
    }

    private static Dictionary<string, string> Inherited( ) => System
        .Environment.GetEnvironmentVariables( )
        .Cast<DictionaryEntry>( )
        .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

    /// <summary>A path in one of the private XDG folders, such as <c>XDG_STATE_HOME</c> or <c>TMPDIR</c>.</summary>
    public string Private( string folder, string name ) => Path.Combine( Environment[folder], name );

    /// <summary>Writes a configuration file into the private config folder and returns its path.</summary>
    public string Config( string name, JsonNode configuration )
    {
        var path = Private( ConfigTokens.EnvironmentNames.XDGCONFIGHOME, name );
        File.WriteAllText( path, configuration.ToJsonString( ) );

        return path;
    }

    /// <summary>Runs pointer commands and waits until the helper reports they were all sent.</summary>
    public Task Point( string script, CancellationToken cancellation = default ) =>
        SendPointer( _pointer, Path.Combine( Output, PathNames.PointerTrace ), script, cancellation );

    private async Task SendPointer( Process helper, string log, string script, CancellationToken cancellation )
    {
        var marker = ProtocolNames.Proof +
                     Interlocked
                         .Increment( ref _barrier )
                         .ToString( CultureInfo.InvariantCulture );

        await helper
            .StandardInput.WriteAsync( (script + "\nsleep 100\nbarrier " + marker + "\n").AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await helper
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await HarnessWait
            .Until( ( ) => File.Exists( log ) &&
                           File
                               .ReadAllText( log )
                               .Contains( marker + " ", StringComparison.Ordinal ), helper, "Pointer helper", TimeSpan.FromSeconds( 20 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( !File
            .ReadAllText( log )
            .Contains( "bad command:", StringComparison.Ordinal ), "The pointer helper rejected a command; see " + log );
    }

    /// <summary>Clicks the centre of a node from an application snapshot's UI tree.</summary>
    public Task Click( JsonNode node, string button = "", CancellationToken cancellation = default )
    {
        var (x, y) = Center( node );

        return Point( $"click {x} {y} {button}".TrimEnd( ), cancellation );
    }

    public static (int X, int Y) Center( JsonNode node ) => (( int ) Math.Round( (Number( node, "Left" ) + Number( node, "Right" )) / 2 ),
        ( int ) Math.Round( (Number( node, "Top" ) + Number( node, "Bottom" )) / 2 ));

    private static double Number( JsonNode node, string name ) => node[name]!.GetValue<double>( );

    /// <summary>Runs wtype with these arguments in the compositor, then lets the application handle the keys.</summary>
    public async Task Key( params string[] arguments )
    {
        if ( Options.Compositor == Compositors.ContainerCompositor.Kwin )
        {
            var payload = Convert.ToBase64String( JsonSerializer.SerializeToUtf8Bytes( arguments ) );
            await Point( "wtype " + payload ).ConfigureAwait( false );

            return;
        }

        var result = await ToolProcess
            .Run( PathNames.Wtype, arguments, Nested.Root, Environment, TimeSpan.FromSeconds( 5 ) )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "wtype failed: " + result.Error );
        await Task
            .Delay( 100 )
            .ConfigureAwait( false );
    }

    /// <summary>End wtype option parsing before literal text; a bare hyphen otherwise reads stdin instead of typing a Minus key.</summary>
    public Task Type( string text ) => Options.Compositor == Compositors.ContainerCompositor.Kwin ? Key( text ) : Key( "--", text );

    public Task Press( string key ) => Key( CliOptions.K, key );

    /// <summary>A key with modifiers held, such as <c>Chord( "z", "ctrl", "shift" )</c>.</summary>
    public Task Chord( string key, params string[] modifiers ) => Key( [
        .. modifiers.SelectMany( modifier => new[] { CliOptions.CliOptionsM, modifier } ), CliOptions.K, key,
        .. modifiers
            .Reverse( )
            .SelectMany( modifier => new[] { CliOptions.M, modifier } )
    ] );

    /// <summary>Runs a command through the real command palette: Ctrl+K, the query, then Enter.</summary>
    public async Task Palette( string query )
    {
        await Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await Type( query )
            .ConfigureAwait( false );

        await Press( PropertyNames.Return )
            .ConfigureAwait( false );
    }

    /// <summary>Captures the TEST output, or another named one, with grim into the evidence folder and returns the file.</summary>
    public async Task<string> Screenshot( string name, CancellationToken cancellation = default, int compression = 6, string? output = null )
    {
        var path = Path.Combine( Output, name );
        if ( Options.Compositor == Compositors.ContainerCompositor.Kwin )
        {
            await Compositors.KwinScreenshot.Capture( this, path, output ?? TestOutput, cancellation ).ConfigureAwait( false );

            return path;
        }

        var result = await ToolProcess
            .Run( PathNames.Grim, [ToolingTokens.CliOptions.O, output ?? TestOutput, CliOptions.L, compression.ToString( CultureInfo.InvariantCulture ), path],
                Nested.Root,
                Environment, TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "grim failed: " + result.Error );

        return path;
    }

    /// <summary>Writes JSON evidence, indented, into the evidence folder and returns its path.</summary>
    public string Keep( string name, JsonNode node )
    {
        var path = Path.Combine( Output, name );
        File.WriteAllText( path, node.ToJsonString( IndentedEvidence ) + "\n" );

        return path;
    }

    /// <summary>Whether an overlay layer surface is mapped on the TEST output.</summary>
    public async Task<bool> Mapped( )
    {
        if ( Nested is Compositors.ContainerCompositor )
        {
            return await ApplicationReadyOnOutputs( [TestOutput] ).ConfigureAwait( false );
        }

        var layers = JsonNode
            .Parse( await Nested
                .Control( [CliOptions.J, "layers"] )
                .ConfigureAwait( false ) )?[PropertyNames.TEST]?[PropertyNames.Levels]
            ?.AsObject( );

        return layers is not null &&
               layers.Any( level => level
                                        .Value?.AsArray( )
                                        .Any( item => item?[PropertyNames.Namespace]
                                                          ?.GetValue<string>( ) ==
                                                      ConfigTokens.ProtocolNames.AppId ) ==
                                    true );
    }

    /// <summary>Polls a condition until it holds, failing early when the process it depends on exits.</summary>
    public static Task Wait( Func<bool> condition, Process? process, string what, double seconds = 8, CancellationToken cancellation = default ) =>
        HarnessWait.Until( condition, process, what, TimeSpan.FromSeconds( seconds ), cancellation );

    /// <summary>Like <see cref="Wait"/> for a condition that asks the compositor.</summary>
    public static async Task WaitAsync( Func<Task<bool>> condition, Process? process, string what, double seconds = 8,
        CancellationToken cancellation = default )
    {
        var started = Stopwatch.GetTimestamp( );
        while ( !await condition( )
                   .ConfigureAwait( false ) )
        {
            if ( process is { HasExited: true } )
            {
                throw new IOException( what + " exited; inspect its retained trace." );
            }

            if ( Stopwatch.GetElapsedTime( started ) >= TimeSpan.FromSeconds( seconds ) )
            {
                throw new TimeoutException( what + " did not become ready." );
            }

            await Task
                .Delay( 40, cancellation )
                .ConfigureAwait( false );
        }
    }

    /// <summary>
    /// Starts the application under test, confined to the private folders and, unless told otherwise, with the diagnostics that
    /// answer snapshot commands, and waits until its overlay is mapped.
    /// </summary>
    public async Task<OverlayApp> Launch( string name, IEnumerable<string> arguments, IReadOnlyDictionary<string, string>? environment = null,
        bool diagnostics = true, bool mapped = true, double seconds = 20, string? application = null, bool gpu = false,
        CancellationToken cancellation = default )
    {
        var extra = new Dictionary<string, string>( environment ?? new Dictionary<string, string>( ), StringComparer.Ordinal );
        extra[ToolingTokens.PropertyNames.PATH] = await GrimGuard( cancellation )
                                                      .ConfigureAwait( false ) +
                                                  ":" +
                                                  (extra.GetValueOrDefault( ToolingTokens.PropertyNames.PATH ) ??
                                                   Environment[ToolingTokens.PropertyNames.PATH]);

        if ( diagnostics )
        {
            extra[ToolingTokens.EnvironmentNames.WAYSCRIBEROWNEDDIAGNOSTICS] = "1";
        }

        var process = Nested.Spawn( [.. Options.Command( application ), .. arguments], name, extra, input: true, confined: true, gpu: gpu );
        var app = new OverlayApp( this, name, process );
        _application = app;
        if ( mapped )
        {
            await WaitAsync( Mapped, process, name, seconds, cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 300, cancellation )
                .ConfigureAwait( false );
        }

        return app;
    }

    /// <summary>
    /// The name of the log a guarded application's grim calls are written to; any entry fails the proof. A confined application can write only
    /// its private folders, so the log lives in its TMPDIR and is copied into the evidence when the compositor stops.
    /// </summary>
    private const string GrimLog = "grim-guard.log";

    /// <summary>
    /// A folder whose grim records each call and fails: the application captures in process, so it must never run grim. The harness's own
    /// screenshots resolve the real grim from the compositor's PATH, which this folder is not on. Before the first application starts, a
    /// confined call must be recorded, so a log the sandbox could not write never passes for no calls.
    /// </summary>
    private async Task<string> GrimGuard( CancellationToken cancellation )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "The owned compositor runs on Linux." );
        }

        var folder = Directory.CreateDirectory( Path.Combine( Nested.Root, PathNames.GrimGuard ) ).FullName;

        var script = Path.Combine( folder, PathNames.Grim );
        if ( File.Exists( script ) )
        {
            return folder;
        }

        var log = Private( "TMPDIR", GrimLog );
        File.WriteAllText( script, $"#!/bin/sh\nprintf '%s\\n' \"$*\" >> '{log}'\necho 'grim is not allowed' >&2\nexit 1\n" );
        File.SetUnixFileMode( script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        var environment = new Dictionary<string, string>( Environment, StringComparer.Ordinal )
        {
            [ToolingTokens.PropertyNames.PATH] = folder + ":" + Environment[ToolingTokens.PropertyNames.PATH]
        };

        var confined = Confinement.Command( ["grim", ProtocolNames.GuardCheck], environment, Nested.Root );
        await ToolProcess
            .Run( confined[0], confined.Skip( 1 ), Nested.Root, environment, TimeSpan.FromSeconds( 10 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( File.Exists( log ) && File.ReadAllText( log ) == ProtocolNames.ProtocolNamesGuardCheck,
            "The grim guard did not record a confined call" );

        File.Delete( log );

        return folder;
    }

    /// <summary>Copies a guarded application's grim calls, if any, into the evidence, where <see cref="RequireNoGrim"/> finds them.</summary>
    private void KeepGrimLog( )
    {
        var log = Private( "TMPDIR", GrimLog );
        if ( File.Exists( log ) && new FileInfo( log ).Length > 0 )
        {
            File.Copy( log, Path.Combine( Output, GrimLog ), overwrite: true );
        }
    }

    /// <summary>Fails when any application a proof launched ran grim, in any compositor of the proof.</summary>
    public static void RequireNoGrim( string output )
    {
        if ( !Directory.Exists( output ) )
        {
            return;
        }

        var calls = Directory
            .EnumerateFiles( output, GrimLog, SearchOption.AllDirectories )
            .Where( log => new FileInfo( log ).Length > 0 )
            .ToArray( );

        Proof.Require( calls.Length == 0, "The application ran grim; see " + string.Join( ", ", calls ) );
    }

    /// <summary>Starts a helper in the compositor, such as a clipboard reader; its output goes to <c>name.trace</c>.</summary>
    public Process Spawn( IReadOnlyList<string> command, string name, IReadOnlyDictionary<string, string>? environment = null, bool input = false ) =>
        Nested.Spawn( command, name, environment, input );

    /// <summary>A helper's trace so far, or empty before it wrote anything.</summary>
    public string Trace( string name )
    {
        var path = Path.Combine( Output, name + ToolingTokens.PathNames.Trace );

        return File.Exists( path ) ? File.ReadAllText( path ) : "";
    }

    public async ValueTask DisposeAsync( )
    {
        try
        {
            if ( !_pointer.HasExited )
            {
                // Release every button before the helper goes away, whatever the proof did last.
                await _pointer
                    .StandardInput.WriteAsync( "up\nup middle\nup right\n" )
                    .ConfigureAwait( false );

                await _pointer
                    .StandardInput.FlushAsync( )
                    .ConfigureAwait( false );
            }
        }
        catch ( IOException )
        {
            // The helper already exited; disposal below still stops every owned process.
        }
        finally
        {
            KeepGrimLog( );
            Nested.Dispose( );
        }
    }
}
