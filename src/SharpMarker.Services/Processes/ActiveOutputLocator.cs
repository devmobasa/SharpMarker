using System.Net.Sockets;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Processes;

/// <summary>
/// Bounded lookup of the focused output and the pointer. Hyprland is asked over its request socket, which costs no process start;
/// <c>hyprctl</c> asks when the socket cannot be used. Sway is asked through <c>swaymsg</c>. grim -l has no reliable focused-output contract.
/// </summary>
public sealed class ActiveOutputLocator( TimeProvider time )
{
    /// <summary>How long Hyprland may take to answer over its socket, where it answers in a few milliseconds.</summary>
    private static readonly TimeSpan SocketTimeout = TimeSpan.FromMilliseconds( 500 );

    public async Task<string?> FindAsync( CancellationToken cancellationToken = default )
    {
        var outputs = await OutputsAsync( cancellationToken )
            .ConfigureAwait( false );

        cancellationToken.ThrowIfCancellationRequested( );
        if ( outputs is null )
        {
            return null;
        }

        try
        {
            return FocusedName( outputs );
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    public async Task<Point2?> FindPointerAsync( CancellationToken stop )
    {
        if ( !IsHyprland( ) )
        {
            return null;
        }

        var position = await AskHyprlandAsync( LocalNames.CursorPosition, stop )
            .ConfigureAwait( false );

        stop.ThrowIfCancellationRequested( );

        return position is null ? null : PointerPosition( position );
    }

    private Task<string?> OutputsAsync( CancellationToken stop )
    {
        if ( IsHyprland( ) )
        {
            return AskHyprlandAsync( LocalNames.Monitors, stop );
        }

        if ( !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.SWAYSOCK ) ) )
        {
            return ReadAsync( LocalNames.Swaymsg, [CliOptions.T, LocalNames.GetOutputs, CliOptions.R], stop );
        }

        return Task.FromResult<string?>( null );
    }

    private static bool IsHyprland( ) => !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( EnvironmentNames.HYPRLANDINSTANCESIGNATURE ) );

    /// <summary>
    /// Hyprland's JSON answer to <paramref name="request"/>, or null. A socket that fails or gives an unreadable answer leaves the question to
    /// <c>hyprctl</c>. A compositor that does not answer in time does not: <c>hyprctl</c> would wait for the same socket.
    /// </summary>
    private async Task<string?> AskHyprlandAsync( string request, CancellationToken stop )
    {
        if ( HyprlandRequests.SocketPath( ) is { } socket )
        {
            using var deadline = Deadline.Start( SocketTimeout, time, stop );
            try
            {
                var answer = await HyprlandRequests.AskAsync( socket, LocalNames.JsonPrefix + request, deadline.Token )
                    .ConfigureAwait( false );

                if ( IsJson( answer ) )
                {
                    return answer;
                }
            }
            catch ( OperationCanceledException ) when ( deadline.HasExpired )
            {
                return null;
            }
            catch ( Exception error ) when ( error is SocketException or IOException )
            {
                // hyprctl asks below, and finds the instance in ways of its own.
            }
        }

        return await ReadAsync( LocalNames.Hyprctl, [CliOptions.J, request], stop )
            .ConfigureAwait( false );
    }

    private static bool IsJson( string answer )
    {
        try
        {
            using var document = JsonDocument.Parse( answer );

            return true;
        }
        catch ( JsonException )
        {
            return false;
        }
    }

    internal static Point2? PointerPosition( string json )
    {
        try
        {
            using var document = JsonDocument.Parse( json );
            var root = document.RootElement;
            if ( root.ValueKind == JsonValueKind.Object && Coordinate( root, "x" ) is { } x && Coordinate( root, "y" ) is { } y )
            {
                return new( x, y );
            }
        }
        catch ( JsonException )
        {
            return null;
        }

        return null;
    }

    private static float? Coordinate( JsonElement root, string name ) =>
        root.TryGetProperty( name, out var value ) && value.ValueKind == JsonValueKind.Number && value.TryGetSingle( out var number ) &&
        float.IsFinite( number ) ? number : null;

    private static async Task<string?> ReadAsync( string command, string[] arguments, CancellationToken stop )
    {
        var limits = new ProcessLimits( TimeSpan.FromSeconds( 2 ), OutputBytes: 64 * 1024, Lifetime: ChildLifetime.Owned );
        var result = await new ProcessRunner( )
            .RunAsync( command, arguments, limits, cancellationToken: stop )
            .ConfigureAwait( false );

        return result.Success ? result.Text : null;
    }

    internal static string? FocusedName( string json )
    {
        using var document = JsonDocument.Parse( json );
        if ( document.RootElement.ValueKind != JsonValueKind.Array )
        {
            return null;
        }

        var focused = document
            .RootElement.EnumerateArray( )
            .Where( item => item.TryGetProperty( JsonFields.Focused, out var value ) &&
                            value.ValueKind == JsonValueKind.True &&
                            item.TryGetProperty( ConfigTokens.JsonFields.Name, out var name ) &&
                            name.ValueKind == JsonValueKind.String )
            .ToArray( );

        return focused.Length == 1
            ? focused[0]
                .GetProperty( ConfigTokens.JsonFields.Name )
                .GetString( )
            : null;
    }
}

file static class LocalNames
{
    internal const string CursorPosition = "cursorpos";

    internal const string GetOutputs = "get_outputs";

    internal const string Hyprctl = "hyprctl";

    /// <summary>Asks Hyprland's request socket for JSON, as <c>hyprctl -j</c> does.</summary>
    internal const string JsonPrefix = "j/";

    internal const string Monitors = "monitors";

    internal const string Swaymsg = "swaymsg";
}
