using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Shortcuts;

/// <summary>
/// Hyprland's event socket as part of a hold's source: a configuration reload drops an armed release, so <see cref="Ended"/> completes on
/// <c>configreloaded</c>, at the end of the stream or on a read error, and the global shortcuts session of that generation ends with it.
/// The socket counts as ready only once it delivered the daemon's own custom event with a fresh nonce; a connection alone is not enough.
/// </summary>
public sealed class HyprlandEvents : IDisposable
{
    /// <summary>The compositor build the hold bindings were proven on; another one gets a warning once per daemon.</summary>
    public const string ProvenCommit = "efb50993780079460b0cbed1363e2166a2de1d9f";

    private static int _warned;

    private readonly Socket _socket;

    private readonly StreamReader _reader;

    private readonly TaskCompletionSource _ended = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private HyprlandEvents( Socket socket )
    {
        _socket = socket;
        _reader = new( new NetworkStream( socket, ownsSocket: false ) );
    }

    /// <summary>Completes when a reload, the end of the stream or a read error ends this generation.</summary>
    public Task Ended => _ended.Task;

    /// <summary>The event socket of the Hyprland instance this daemon runs in, ready; null outside Hyprland.</summary>
    public static async Task<HyprlandEvents?> ConnectAsync( ILogger logger, CancellationToken stop, string hyprctl = "hyprctl" )
    {
        if ( InstanceDirectory( ) is not { } directory )
        {
            return null;
        }

        await WarnOnUnprovenBuild( logger, hyprctl, stop )
            .ConfigureAwait( false );

        var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        using var guard = new FailureGuard<Socket>( socket );
        await socket
            .ConnectAsync( new UnixDomainSocketEndPoint( Path.Combine( directory, LocalNames.Socket2Sock ) ), stop )
            .ConfigureAwait( false );

        var events = new HyprlandEvents( socket );
        await events
            .Ready( hyprctl, stop )
            .ConfigureAwait( false );

        _ = events.Watch( );
        guard.Keep( );

        return events;
    }

    /// <summary>The directory that holds the sockets of the Hyprland instance this process runs in; null outside Hyprland.</summary>
    internal static string? InstanceDirectory( )
    {
        var signature = Environment.GetEnvironmentVariable( EnvironmentNames.HYPRLANDINSTANCESIGNATURE );
        var runtime = Environment.GetEnvironmentVariable( LocalNames.XDGRUNTIMEDIR );
        if ( string.IsNullOrEmpty( signature ) || string.IsNullOrEmpty( runtime ) )
        {
            return null;
        }

        return Path.Combine( runtime, LocalNames.Hypr, signature );
    }

    /// <summary>Watches a socket that is already connected and ready, as a stand-in compositor's.</summary>
    internal static HyprlandEvents Watching( Socket socket )
    {
        var events = new HyprlandEvents( socket );
        _ = events.Watch( );

        return events;
    }

    /// <summary>Asks the compositor for a custom event with a fresh nonce and waits until the socket delivers it.</summary>
    private async Task Ready( string hyprctl, CancellationToken stop )
    {
        var marker = "wayscriber-ready," + Convert.ToHexStringLower( RandomNumberGenerator.GetBytes( 8 ) );
        var runner = new ProcessRunner( );
        var limits = new ProcessLimits( TimeSpan.FromSeconds( 5 ), OutputBytes: 4096, Lifetime: ChildLifetime.Owned );

        // A Lua configuration takes the Lua dispatcher; the classic one takes the plain form.
        var lua = await runner
            .RunAsync( hyprctl, ["dispatch", $"hl.dsp.event(\"{marker}\")"], limits, cancellationToken: stop )
            .ConfigureAwait( false );

        if ( !lua.Success ||
             !lua
                 .Text.Trim( )
                 .Equals( "ok", StringComparison.OrdinalIgnoreCase ) )
        {
            await runner
                .RunAsync( hyprctl, ["dispatch", "event", marker], limits, cancellationToken: stop )
                .ConfigureAwait( false );
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( await _reader
                   .ReadLineAsync( deadline.Token )
                   .ConfigureAwait( false ) is { } line )
        {
            if ( line == "custom>>" + marker )
            {
                return;
            }
        }

        throw new IOException( "The Hyprland event socket closed before it was ready." );
    }

    private async Task Watch( )
    {
        try
        {
            while ( await _reader
                       .ReadLineAsync( )
                       .ConfigureAwait( false ) is { } line )
            {
                if ( line.StartsWith( "configreloaded>>", StringComparison.Ordinal ) )
                {
                    break;
                }
            }
        }
        catch ( Exception error ) when ( error is IOException or ObjectDisposedException or SocketException )
        {
            // A read error ends the generation as the end of the stream does.
        }

        _ended.TrySetResult( );
    }

    private static async Task WarnOnUnprovenBuild( ILogger logger, string hyprctl, CancellationToken stop )
    {
        if ( Interlocked.Exchange( ref _warned, 1 ) == 1 )
        {
            return;
        }

        var commit = await CompositorCommitAsync( hyprctl, stop )
            .ConfigureAwait( false );

        if ( commit != ProvenCommit )
        {
            logger.LogWarning(
                "The hold-to-draw bindings are proven on Hyprland 0.56.2 ({Proven}); this compositor reports {Commit}. Check " +
                "that a held key's release still arrives after upgrades.", ProvenCommit[..7], commit ?? "no commit" );
        }
    }

    /// <summary>The running Hyprland's source commit from <c>hyprctl version -j</c>, or null when it cannot tell.</summary>
    public static async Task<string?> CompositorCommitAsync( string hyprctl = "hyprctl", CancellationToken stop = default )
    {
        var result = await new ProcessRunner( )
            .RunAsync( hyprctl, ["version", CliOptions.J], new( TimeSpan.FromSeconds( 5 ), OutputBytes: 64 * 1024, Lifetime: ChildLifetime.Owned ),
                cancellationToken: stop )
            .ConfigureAwait( false );

        return result.Success ? Commit( result.Text ) : null;
    }

    internal static string? Commit( string json )
    {
        try
        {
            using var document = JsonDocument.Parse( json );

            return document.RootElement.TryGetProperty( LocalNames.Commit, out var commit ) ? commit.GetString( ) : null;
        }
        catch ( JsonException )
        {
            return null;
        }
    }

    public void Dispose( )
    {
        _socket.Dispose( );
        _reader.Dispose( );
        _ended.TrySetResult( );
    }
}

file static class LocalNames
{
    internal const string Commit = "commit";

    internal const string Hypr = "hypr";

    internal const string Socket2Sock = ".socket2.sock";

    internal const string XDGRUNTIMEDIR = "XDG_RUNTIME_DIR";
}
