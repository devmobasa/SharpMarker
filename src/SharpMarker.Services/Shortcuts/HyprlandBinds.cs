using System.Collections.Immutable;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Shortcuts;

/// <summary>Whether Hyprland's binds could be read.</summary>
public enum HyprlandBindsStatus
{
    /// <summary>This process does not run inside Hyprland; nothing about Hyprland applies.</summary>
    NotHyprland,

    Read,

    /// <summary>Hyprland runs, but its request socket did not answer in time or answered with something unreadable.</summary>
    Unavailable
}

/// <summary>One reading of Hyprland's binds; <paramref name="Problem"/> says in English why it is <see cref="HyprlandBindsStatus.Unavailable"/>.</summary>
public sealed record HyprlandBindsReading( HyprlandBindsStatus Status, ImmutableArray<HyprlandBind> Binds, string? Problem = null )
{
    public static HyprlandBindsReading NotHyprland { get; } = new( HyprlandBindsStatus.NotHyprland, [] );

    public static HyprlandBindsReading Unavailable( string problem ) => new( HyprlandBindsStatus.Unavailable, [], problem );
}

/// <summary>
/// Reads the running Hyprland's binds over its request socket, <c>.socket.sock</c> in the instance directory, with the request
/// <c>j/binds</c>. Hyprland answers with one JSON array and closes the connection. A reading never waits longer than its timeout.
/// </summary>
public static class HyprlandBinds
{
    /// <summary>How long a reading waits for Hyprland's answer; Hyprland answers in milliseconds.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds( 1 );

    /// <summary>The binds of the Hyprland instance this process runs in, or <see cref="HyprlandBindsReading.NotHyprland"/> elsewhere.</summary>
    public static Task<HyprlandBindsReading> ReadAsync( CancellationToken stop = default )
    {
        if ( HyprlandRequests.SocketPath( ) is not { } socket )
        {
            return Task.FromResult( HyprlandBindsReading.NotHyprland );
        }

        return ReadAsync( socket, Timeout, stop );
    }

    /// <summary>The binds Hyprland's request socket at <paramref name="socket"/> reports, waiting at most <paramref name="timeout"/>.</summary>
    internal static async Task<HyprlandBindsReading> ReadAsync( string socket, TimeSpan timeout, CancellationToken stop )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( timeout );
        try
        {
            var reply = await HyprlandRequests.AskAsync( socket, LocalNames.BindsRequest, deadline.Token )
                .ConfigureAwait( false );

            return Parse( reply );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return Failed( new TimeoutException( "Hyprland did not answer the binds request in time." ) );
        }
        catch ( Exception error ) when ( error is SocketException or IOException )
        {
            return Failed( error );
        }
    }

    /// <summary>Reads the answer to <c>j/binds</c>; anything but a JSON array of binds makes the reading unavailable.</summary>
    public static HyprlandBindsReading Parse( string json )
    {
        try
        {
            var binds = JsonSerializer.Deserialize( json, HyprlandJson.Default.HyprlandBindArray );
            if ( binds is null )
            {
                return Failed( new InvalidDataException( "Hyprland answered the binds request with null." ) );
            }

            return new HyprlandBindsReading( HyprlandBindsStatus.Read, [.. binds] );
        }
        catch ( JsonException error )
        {
            return Failed( error );
        }
    }

    private static HyprlandBindsReading Failed( Exception error ) => HyprlandBindsReading.Unavailable( error.Message );
}

[JsonSerializable( typeof( HyprlandBind[] ) )]
internal sealed partial class HyprlandJson : JsonSerializerContext;

file static class LocalNames
{
    internal const string BindsRequest = "j/binds";
}
