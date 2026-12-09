using Microsoft.Extensions.Logging;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Shortcuts;

/// <summary>
/// Watches logind for this session's <c>Lock</c> and <c>Unlock</c> signals and changes to <c>LockedHint</c>. The signals are requests,
/// and the locker maintains the hint, so the watcher depends on the desktop reporting its locks to logind.
/// </summary>
public sealed class SessionLockWatch : IDisposable
{
    private const string Login = "org.freedesktop.login1";

    private readonly CancellationTokenSource _stop = new( );

    private readonly Task _work;

    private DBusConnection? _connection;

    /// <param name="changed">Called on a bus thread with the reported lock state.</param>
    /// <param name="address">The system bus; null for the environment's.</param>
    /// <param name="session">The logind session id; null for <c>XDG_SESSION_ID</c>.</param>
    public SessionLockWatch( Action<bool> changed, ILogger logger, string? address = null, string? session = null )
    {
        _work = Task.Run( async ( ) =>
        {
            try
            {
                await Watch( changed, address, session ?? Environment.GetEnvironmentVariable( LocalNames.XDGSESSIONID ) )
                    .ConfigureAwait( false );
            }
            catch ( Exception error ) when ( error is DBusExceptionBase or IOException or TimeoutException or OperationCanceledException )
            {
                // A watch that could not start holds no bus connection open until shutdown, nor one made after a dispose that came first.
                Volatile
                    .Read( ref _connection )
                    ?.Dispose( );

                logger.LogInformation( "Session lock watch unavailable: {Reason}. Held drawing still ends at a locked release or its deadline.",
                    error.Message );
            }
        } );
    }

    private async Task Watch( Action<bool> changed, string? address, string? session )
    {
        if ( string.IsNullOrEmpty( session ) )
        {
            throw new IOException( "this process has no logind session id" );
        }

        var connection = new DBusConnection( address ?? DBusAddress.System ?? throw new IOException( "No system bus." ) );
        // Published with a full fence, then the stop read: a dispose that read no connection has cancelled by now, and the failure path closes it.
        Interlocked.Exchange( ref _connection, connection );
        _stop.Token.ThrowIfCancellationRequested( );
        await connection
            .ConnectAsync( )
            .AsTask( )
            .WaitAsync( TimeSpan.FromSeconds( 10 ), _stop.Token )
            .ConfigureAwait( false );

        var path = await connection
            .CallMethodAsync( GetSession( connection, session ), static ( message, _ ) => message
                .GetBodyReader( )
                .ReadObjectPathAsString( ) )
            .WaitAsync( TimeSpan.FromSeconds( 10 ), _stop.Token )
            .ConfigureAwait( false );

        foreach ( var (signal, locked) in new[] { ("Lock", true), ("Unlock", false) } )
        {
            await connection
                .WatchSignalAsync<bool>( Login, path, Login + LocalNames.Session, signal, ( _, _ ) => locked, notification =>
                {
                    if ( notification.HasValue )
                    {
                        changed( notification.Value );
                    }
                }, ObserverFlags.None, emitOnCapturedContext: false )
                .ConfigureAwait( false );
        }

        await connection
            .WatchSignalAsync<bool?>( Login, path, ProtocolNames.OrgFreedesktopDBusProperties, "PropertiesChanged",
                static ( message, _ ) => LockedHint( message ), notification =>
                {
                    if ( notification is { HasValue: true, Value: { } locked } )
                    {
                        changed( locked );
                    }
                }, ObserverFlags.None, emitOnCapturedContext: false )
            .ConfigureAwait( false );
    }

    private static MessageBuffer GetSession( DBusConnection connection, string session )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( Login, LocalNames.OrgFreedesktopLogin1, Login + LocalNames.Manager, "GetSession", ProtocolNames.S );
        writer.WriteString( session );

        return writer.CreateMessage( );
    }

    /// <summary>The reported value of <c>LockedHint</c>, if this change includes it.</summary>
    private static bool? LockedHint( Message message )
    {
        var reader = message.GetBodyReader( );
        if ( reader.ReadString( ) != Login + LocalNames.Session )
        {
            return null;
        }

        var changed = reader.ReadDictionaryOfStringToVariantValue( );

        return changed.TryGetValue( LocalNames.LockedHint, out var hint ) && hint.Type == VariantValueType.Bool ? hint.GetBool( ) : null;
    }

    private int _disposed;

    public void Dispose( )
    {
        if ( Interlocked.Exchange( ref _disposed, 1 ) == 1 )
        {
            return;
        }

        _stop.Cancel( );
        Volatile
            .Read( ref _connection )
            ?.Dispose( );

        try
        {
            _work.Wait( TimeSpan.FromSeconds( 3 ) );
        }
        catch ( AggregateException )
        {
            // The watch logs its own failure.
        }

        // A watch still running past the wait may still read the token: it goes once the watch ends.
        _ = _work.ContinueWith( _ => _stop.Dispose( ), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );
    }
}

file static class LocalNames
{
    internal const string LockedHint = "LockedHint";

    internal const string Manager = ".Manager";

    internal const string OrgFreedesktopLogin1 = "/org/freedesktop/login1";

    internal const string Session = ".Session";

    internal const string XDGSESSIONID = "XDG_SESSION_ID";
}
