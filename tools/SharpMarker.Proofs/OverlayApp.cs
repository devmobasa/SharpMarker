using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>An application started by a proof, with the diagnostics commands it answers on standard input.</summary>
internal sealed class OverlayApp( OwnedOverlay overlay, string name, Process process )
{
    private int _snapshots;

    public string Name => name;

    public Process Process => process;

    /// <summary>Everything the application has written to its log so far.</summary>
    public string Log => overlay.Trace( name );

    /// <summary>Sends one diagnostics command line.</summary>
    public async Task Send( string line )
    {
        await process
            .StandardInput.WriteAsync( (line + "\n").AsMemory( ) )
            .ConfigureAwait( false );

        await process
            .StandardInput.FlushAsync( )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// Asks for a snapshot: the application paints its frame to a PNG and writes its session, UI tree and state beside it. The files
    /// stay in the private temporary folder; <paramref name="keep"/> copies them into the evidence folder under that name.
    /// </summary>
    public async Task<AppSnapshot> Snapshot( string? keep = null, CancellationToken cancellation = default )
    {
        var index = Interlocked
            .Increment( ref _snapshots )
            .ToString( ValueFormats.Value00, CultureInfo.InvariantCulture );

        var path = overlay.Private( "TMPDIR", name + "-" + index + StorageNames.Png );
        await Send( "snapshot " + path )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( path ) && new FileInfo( path ).Length > 0 && File.Exists( path + LocalNames.SessionJson ), process, name + " snapshot",
                15, cancellation )
            .ConfigureAwait( false );

        if ( keep is not null )
        {
            var destination = Path.Combine( overlay.Output, keep );
            foreach ( var suffix in new[] { "", StorageNames.SessionJson, StorageNames.UiJson, LocalNames.StateJson }.Where( suffix =>
                         File.Exists( path + suffix ) ) )
            {
                File.Copy( path + suffix, destination + suffix, overwrite: true );
            }

            path = destination;
        }

        return new( path );
    }

    /// <summary>
    /// Takes snapshots until one satisfies the condition and returns it. The proof fails with the message when none does in time, so a
    /// step that must settle, such as an undo or a paste, says what did not happen.
    /// </summary>
    public async Task<AppSnapshot> SnapshotUntil( Func<AppSnapshot, bool> condition, string message, double seconds = 8,
        CancellationToken cancellation = default )
    {
        var started = Stopwatch.GetTimestamp( );
        while ( true )
        {
            var snapshot = await Snapshot( cancellation: cancellation )
                .ConfigureAwait( false );

            if ( condition( snapshot ) )
            {
                return snapshot;
            }

            if ( Stopwatch.GetElapsedTime( started ) >= TimeSpan.FromSeconds( seconds ) )
            {
                await Snapshot( "failure-" + name + ".png", cancellation ).ConfigureAwait( false );

                throw new ProofFailure( message );
            }

            await Task
                .Delay( 40, cancellation )
                .ConfigureAwait( false );
        }
    }

    /// <summary>
    /// Asks for a reference render of the current view under this file name in the private temporary folder, with the session,
    /// UI tree and state beside it, and waits until it is written.
    /// </summary>
    public async Task<AppSnapshot> Reference( string file, CancellationToken cancellation = default )
    {
        var path = overlay.Private( "TMPDIR", file );
        await Send( "reference " + path )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => File.Exists( path ) && new FileInfo( path ).Length > 0, process, name + " reference", 8, cancellation )
            .ConfigureAwait( false );

        return new( path );
    }

    /// <summary>Signals the application itself, inside its sandbox.</summary>
    public void Signal( HarnessSignal signal ) => overlay.Nested.SignalApplication( process, signal );

    /// <summary>Waits for the application to exit and returns its exit code.</summary>
    public async Task<int> Exit( double seconds = 15 )
    {
        await process
            .WaitForExitAsync( )
            .WaitAsync( TimeSpan.FromSeconds( seconds ) )
            .ConfigureAwait( false );

        return process.ExitCode;
    }

    /// <summary>Signals the application and requires a clean exit.</summary>
    public async Task Stop( HarnessSignal signal = HarnessSignal.Terminate, double seconds = 15 )
    {
        Signal( signal );
        var code = await Exit( seconds )
            .ConfigureAwait( false );

        Proof.Require( code == 0, $"{name} exited with {code} after {signal}" );
    }
}

/// <summary>A snapshot's PNG and the session, UI tree and state the application wrote beside it.</summary>
internal sealed class AppSnapshot( string image )
{
    public string Image => image;

    public JsonObject Session { get; } = Read( image + LocalNames.SessionJson )
        .AsObject( );

    public JsonArray Ui => Read( image + LocalNames.UiJson )
        .AsArray( );

    public JsonObject State => Read( image + LocalNames.StateJson )
        .AsObject( );

    private static JsonNode Read( string path ) => JsonNode.Parse( File.ReadAllText( path ) ) ?? throw new InvalidDataException( "Empty " + path );

    public JsonObject Document => Session[ToolingTokens.PropertyNames.Document]!.AsObject( );

    public JsonObject ActiveScene => SceneShapes.ActiveScene( Session );

    /// <summary>The active scene's shapes, each merged with its geometry from the pool, as the stored session splits them.</summary>
    public IReadOnlyList<JsonObject> Shapes => SceneShapes.Merged( Session );

    /// <summary>The UI nodes with this key, in tree order.</summary>
    public IEnumerable<JsonObject> Nodes( string key ) => Ui
        .OfType<JsonObject>( )
        .Where( node => node[PropertyNames.Key]
                            ?.GetValue<string>( ) ==
                        key );
}

/// <summary>Reads shapes the way the stored session lays them out: records in the scene, geometry in a shared pool.</summary>
internal static class SceneShapes
{
    public static JsonObject ActiveScene( JsonObject session )
    {
        var document = session[ToolingTokens.PropertyNames.Document]!.AsObject( );
        var active = document[LocalNames.ActiveScene]
            ?.GetValue<string>( );

        return document[ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .OfType<JsonObject>( )
            .Single( scene => scene[PropertyNames.Id]
                                  ?.GetValue<string>( ) ==
                              active );
    }

    public static IReadOnlyList<JsonObject> Merged( JsonObject session )
    {
        var pool = session[ToolingTokens.PropertyNames.GeometryPool]
            ?.AsObject( );

        var merged = new List<JsonObject>( );
        foreach ( var record in ActiveScene( session )[ToolingTokens.PropertyNames.Shapes]!
                     .AsArray( )
                     .OfType<JsonObject>( ) )
        {
            var shape = record
                .DeepClone( )
                .AsObject( );

            if ( record[ToolingTokens.PropertyNames.Geometry]
                     ?.GetValue<string>( ) is { } id &&
                 pool?[id] is JsonObject geometry )
            {
                foreach ( var (key, value) in geometry )
                {
                    shape[key] = value?.DeepClone( );
                }
            }

            merged.Add( shape );
        }

        return merged;
    }
}

file static class LocalNames
{
    internal const string ActiveScene = "activeScene";

    internal const string SessionJson = ".session.json";

    internal const string StateJson = ".state.json";

    internal const string UiJson = ".ui.json";
}
