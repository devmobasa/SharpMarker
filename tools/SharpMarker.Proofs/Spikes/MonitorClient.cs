using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

/// <summary>
/// Drives <see cref="MonitorSurfaces"/> in the owned compositor: each command waits for its acknowledgement, and a mark splits the
/// event log so a step reads only the events that followed it.
/// </summary>
internal sealed class MonitorClient( OwnedOverlay overlay, Process process )
{
    private const string Trace = "monitor-surfaces";

    private const double ReadySeconds = 20;

    private int _sequence;

    public static async Task<MonitorClient> Start( OwnedOverlay overlay, int surfaces, CancellationToken cancellation )
    {
        var socket = overlay.Private( EnvironmentNames.XDGRUNTIMEDIR, overlay.Environment[ToolingTokens.EnvironmentNames.WAYLANDDISPLAY] );
        var process = overlay.Spawn( [overlay.Options.Dotnet, typeof( Program ).Assembly.Location, LocalNames.P1Monitors, socket], Trace, input: true );
        var client = new MonitorClient( overlay, process );
        await OwnedOverlay
            .Wait( ( ) => client
                .Events( )
                .Any( line => Name( line ) == LocalNames.Ready ), process, "The monitor surfaces", ReadySeconds, cancellation )
            .ConfigureAwait( false );

        var ready = client
            .Events( )
            .First( line => Name( line ) == LocalNames.Ready );

        Proof.Require( ready[LocalNames.Surfaces]!.GetValue<int>( ) == surfaces, $"The monitor client made {ready[LocalNames.Surfaces]} surfaces" );

        return client;
    }

    /// <summary>Every event the client has written so far, in order.</summary>
    public IReadOnlyList<JsonObject> Events( ) => overlay
        .Trace( Trace )
        .Split( '\n' )
        .Where( line => line.StartsWith( '{' ) )
        .Select( line => JsonNode.Parse( line )!.AsObject( ) )
        .ToArray( );

    public static string Name( JsonObject line ) => line[LocalNames.Event]!.GetValue<string>( );

    public static int Surface( JsonObject line ) => line[LocalNames.Surface]!.GetValue<int>( );

    /// <summary>Sends a command and waits for its acknowledgement; returns how many events came before it.</summary>
    public async Task<int> Send( string command, CancellationToken cancellation = default )
    {
        var id = (++_sequence).ToString( CultureInfo.InvariantCulture );
        Proof.Require( !process.HasExited, "The monitor client exited before " + command );
        await process
            .StandardInput.WriteLineAsync( (command + " " + id).AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await process
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => IsAcknowledged( id ), process, "Monitor client acknowledgement " + id, cancellation: cancellation )
            .ConfigureAwait( false );

        return Events( ).Count;
    }

    public Task<int> Mark( CancellationToken cancellation = default ) => Send( LocalNames.Mark, cancellation );

    /// <summary>The events after a mark, once the compositor has had time to deliver what the step caused.</summary>
    public async Task<IReadOnlyList<JsonObject>> Since( int mark, CancellationToken cancellation = default )
    {
        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await Send( LocalNames.Mark, cancellation )
            .ConfigureAwait( false );

        return Events( )
            .Skip( mark )
            .Where( line => Name( line ) != LocalNames.Ack )
            .ToArray( );
    }

    public async Task Finish( CancellationToken cancellation = default )
    {
        await process
            .StandardInput.WriteLineAsync( LocalNames.Quit.AsMemory( ), cancellation )
            .ConfigureAwait( false );

        await process
            .StandardInput.FlushAsync( cancellation )
            .ConfigureAwait( false );

        await process
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        Proof.Require( process.ExitCode == 0, "The monitor client failed on exit." );
    }

    private bool IsAcknowledged( string id ) => Events( )
        .Any( line => Name( line ) == LocalNames.Ack && line[LocalNames.Id]!.GetValue<string>( ) == id );
}

file static class LocalNames
{
    internal const string Ack = "ack";

    internal const string Event = "event";

    internal const string Id = "id";

    internal const string Mark = "mark";

    internal const string P1Monitors = "--p1-monitors";

    internal const string Quit = "quit";

    internal const string Ready = "ready";

    internal const string Surface = "surface";

    internal const string Surfaces = "surfaces";
}
