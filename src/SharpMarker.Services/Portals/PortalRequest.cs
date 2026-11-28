using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Tmds.DBus.Protocol;
using static SharpMarker.Services.ObservedTasks;

namespace SharpMarker.Services.Portals;

internal sealed record PortalResponse( string Path, uint Code, Dictionary<string, VariantValue> Results, long ArrivedAt, TimeSpan AfterRequest );

internal sealed class PortalRequestException( string message ) : Exception( message );

/// <summary>Owns one portal request connection, subscriptions, handle and bounded cancellation cleanup.</summary>
internal sealed class PortalRequest( DBusConnection connection, ILogger logger, TimeProvider clock ) : IDisposable
{
    private const string PortalService = "org.freedesktop.portal.Desktop";

    private const string PortalPath = "/org/freedesktop/portal/desktop";

    private const string RequestInterface = "org.freedesktop.portal.Request";

    private const string BusService = "org.freedesktop.DBus";

    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds( 2 );

    public static string PredictRequestPath( string uniqueName, string token ) =>
        $"{PortalPath}/request/{uniqueName.TrimStart( ':' ).Replace( '.', '_' )}/{token}";

    /// <summary>
    /// Bounds the responses held before the reply. This connection makes one request, so only its
    /// own response can legitimately arrive; the bound limits what a misbehaving portal can make it hold.
    /// </summary>
    private const int MaximumEarlyResponses = 4;

    private readonly TaskCompletionSource<PortalResponse> _ended = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly Lock _gate = new( );

    private readonly Dictionary<string, PortalResponse> _earlyResponses = new( StringComparer.Ordinal );

    private IDisposable? _responseWatch;

    private IDisposable? _ownerWatch;

    private string? _portalOwner;

    private string? _predictedPath;

    private string? _handle;

    private Task<string>? _openCall;

    // When request was sent: an answer is timed from here.
    private long _sentAt;

    public async Task<PortalResponse> RunAsync( Func<string, MessageBuffer> createCall, TimeSpan deadline, CancellationToken cancellationToken,
        bool waitForUser = false )
    {
        string? handle = null;
        _ = Observe( _ended.Task );
        try
        {
            using var timer = new CancellationTokenSource( deadline, clock );
            using var startup = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken, timer.Token );
            handle = await StartAsync( createCall, startup.Token )
                .ConfigureAwait( false );

            return await _ended
                .Task.WaitAsync( waitForUser ? cancellationToken : startup.Token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException )
        {
            if ( handle is not null )
            {
                await CloseAsync( handle )
                    .ConfigureAwait( false );
            }
            else if ( _openCall is { } call )
            {
                await CloseWhenOpenedAsync( call )
                    .ConfigureAwait( false );
            }

            cancellationToken.ThrowIfCancellationRequested( );

            throw new TimeoutException( $"The desktop portal did not open its request within {deadline.TotalSeconds:0} s." );
        }
        catch
        {
            if ( handle is not null )
            {
                await CloseAsync( handle )
                    .ConfigureAwait( false );
            }

            throw;
        }
    }

    public void Dispose( )
    {
        _responseWatch?.Dispose( );
        _ownerWatch?.Dispose( );
    }

    private async Task<string> StartAsync( Func<string, MessageBuffer> createCall, CancellationToken cancellationToken )
    {
        await connection
            .ConnectAsync( )
            .AsTask( )
            .WaitAsync( cancellationToken )
            .ConfigureAwait( false );

        _portalOwner = await GetPortalOwnerAsync( cancellationToken )
            .ConfigureAwait( false );

        _ownerWatch = await connection
            .WatchSignalAsync<(string Name, string OldOwner, string NewOwner)>( BusService, PathNames.OrgFreedesktopDBus, BusService, "NameOwnerChanged",
                static ( message, _ ) => ReadNameOwnerChange( message ), OnNameOwnerChanged, ObserverFlags.None, emitOnCapturedContext: false )
            .AsTask( )
            .WaitAsync( cancellationToken )
            .ConfigureAwait( false );

        _portalOwner = await GetPortalOwnerAsync( cancellationToken )
            .ConfigureAwait( false );

        var token = ProtocolNames.Wayscriber + Convert.ToHexStringLower( RandomNumberGenerator.GetBytes( 8 ) );
        var predicted = PredictRequestPath( connection.UniqueName ?? throw new DBusConnectionException( "The bus assigned no unique name." ), token );
        lock ( _gate )
        {
            _predictedPath = predicted;
        }

        _responseWatch = await WatchResponsesAsync( )
            .WaitAsync( cancellationToken )
            .ConfigureAwait( false );

        Volatile.Write( ref _sentAt, clock.GetTimestamp( ) );
        var call = Observe( connection.CallMethodAsync( createCall( token ), ( message, _ ) => message
            .GetBodyReader( )
            .ReadObjectPathAsString( ) ) );

        _openCall = call;
        var first = await Task
            .WhenAny( call, _ended.Task )
            .WaitAsync( cancellationToken )
            .ConfigureAwait( false );

        if ( first == _ended.Task && _ended.Task.IsFaulted )
        {
            await _ended.Task.ConfigureAwait( false );
        }

        var handle = await call
            .WaitAsync( cancellationToken )
            .ConfigureAwait( false );

        AcceptHandle( handle, predicted );
        logger.LogDebug( "portal request {Handle} is open (portal {Owner}).", handle, _portalOwner );

        return handle;
    }

    /// <summary>
    /// Records the request's actual path. A response that already arrived on it, before the reply
    /// was processed, ends the request now; other held responses belong to no request of ours.
    /// </summary>
    private void AcceptHandle( string handle, string predicted )
    {
        if ( handle != predicted )
        {
            // Portals before 0.9 return a path of their own.
            logger.LogDebug( "The desktop portal returned request {Handle}, not the predicted {Predicted}.", handle, predicted );
        }

        PortalResponse? early;
        lock ( _gate )
        {
            _handle = handle;
            _earlyResponses.Remove( handle, out early );
            _earlyResponses.Clear( );
        }

        if ( early is not null )
        {
            _ended.TrySetResult( early with { AfterRequest = clock.GetElapsedTime( Volatile.Read( ref _sentAt ), early.ArrivedAt ) } );
        }
    }

    /// <summary>
    /// The portal's unique name, activating the portal first when it is not running. The name is
    /// matched exactly, so a signal from any other connection cannot end the request.
    /// </summary>
    private async Task<string> GetPortalOwnerAsync( CancellationToken cancellationToken )
    {
        try
        {
            return await GetNameOwnerAsync( cancellationToken )
                .ConfigureAwait( false );
        }
        catch ( DBusErrorReplyException ex ) when ( ex.ErrorName == ProtocolNames.OrgFreedesktopDBusErrorNameHasNoOwner )
        {
            // dbus-daemon refuses StartServiceByName for a running service without a .service file,
            // so activation is only asked for when nobody owns the name.
            await Observe( connection.CallMethodAsync( BusCall( "StartServiceByName", LocalNames.Su, PortalService, 0u ), ( message, _ ) => message
                    .GetBodyReader( )
                    .ReadUInt32( ) ) )
                .WaitAsync( cancellationToken )
                .ConfigureAwait( false );

            return await GetNameOwnerAsync( cancellationToken )
                .ConfigureAwait( false );
        }
    }

    private Task<string> GetNameOwnerAsync( CancellationToken cancellationToken ) => Observe( connection.CallMethodAsync(
            BusCall( "GetNameOwner", ProtocolNames.S, PortalService, null ), ( message, _ ) => message
                .GetBodyReader( )
                .ReadString( ) ) )
        .WaitAsync( cancellationToken );

    /// <summary>Subscribes to every <c>Request.Response</c> from the portal; <see cref = "OnResponse"/> filters by path.</summary>
    private async Task<IDisposable> WatchResponsesAsync( ) => await connection
        .WatchSignalAsync<PortalResponse>( _portalOwner, path: null, RequestInterface, "Response",
            ( message, _ ) => ReadResponse( message, clock.GetTimestamp( ) ), OnResponse,
            ObserverFlags.EmitOnConnectionClosed | ObserverFlags.EmitOnConnectionFailed | ObserverFlags.EmitOnReaderFailed, emitOnCapturedContext: false )
        .ConfigureAwait( false );

    private void OnResponse( Notification<PortalResponse> notification )
    {
        if ( !notification.HasValue )
        {
            _ended.TrySetException( new PortalRequestException( $"The portal request ended without an answer ({notification.Type}): {notification.
                Exception?.Message}" ) );

            return;
        }

        var response = notification.Value;
        lock ( _gate )
        {
            var ours = _handle is { } handle ? response.Path == handle : response.Path == _predictedPath;
            if ( !ours )
            {
                if ( _handle is null && _earlyResponses.Count < MaximumEarlyResponses )
                {
                    _earlyResponses.TryAdd( response.Path, response );
                }
                else
                {
                    logger.LogDebug( "Ignored a portal response for request {Path}.", response.Path );
                }

                return;
            }
        }

        _ended.TrySetResult( response with { AfterRequest = clock.GetElapsedTime( Volatile.Read( ref _sentAt ), response.ArrivedAt ) } );
    }

    private void OnNameOwnerChanged( Notification<(string Name, string OldOwner, string NewOwner)> notification )
    {
        if ( notification is { HasValue: true, Value.Name: PortalService } &&
             notification.Value.OldOwner == _portalOwner &&
             notification.Value.NewOwner != _portalOwner )
        {
            _ended.TrySetException( new PortalRequestException( "The desktop portal stopped while the request was open." ) );
        }
    }

    /// <summary>Waits a bounded time for a pending <c>request</c> reply, then closes the request it names.</summary>
    private async Task CloseWhenOpenedAsync( Task<string> call )
    {
        string handle;
        try
        {
            handle = await call
                .WaitAsync( CloseTimeout )
                .ConfigureAwait( false );
        }
        catch ( Exception ex ) when ( ex is DBusExceptionBase or TimeoutException )
        {
            // No request was opened, or none in time; disposing the connection next drops anything left.
            logger.LogDebug( ex, "No portal request handle to close after cancellation." );

            return;
        }

        await CloseAsync( handle )
            .ConfigureAwait( false );
    }

    private async Task CloseAsync( string handle )
    {
        try
        {
            await Observe( connection.CallMethodAsync( RequestCall( handle ) ) )
                .WaitAsync( CloseTimeout )
                .ConfigureAwait( false );

            logger.LogDebug( "Closed portal request {Handle}.", handle );
        }
        catch ( Exception ex ) when ( ex is DBusExceptionBase or TimeoutException )
        {
            // Disposing the connection next still makes the portal drop the request.
            logger.LogDebug( ex, "Could not close portal request {Handle}.", handle );
        }
    }

    private MessageBuffer BusCall( string member, string signature, string name, uint? flags )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( BusService, PathNames.OrgFreedesktopDBus, BusService, member, signature );
        writer.WriteString( name );
        if ( flags is { } value )
        {
            writer.WriteUInt32( value );
        }

        return writer.CreateMessage( );
    }

    private MessageBuffer RequestCall( string handle )
    {
        using var writer = connection.GetMessageWriter( );
        writer.WriteMethodCallHeader( PortalService, handle, RequestInterface, "Close" );

        return writer.CreateMessage( );
    }

    private static PortalResponse ReadResponse( Message message, long arrivedAt )
    {
        var reader = message.GetBodyReader( );
        var code = reader.ReadUInt32( );
        var results = reader.ReadDictionaryOfStringToVariantValue( );

        return new PortalResponse( message.PathAsString ?? string.Empty, code, results, arrivedAt, TimeSpan.Zero );
    }

    private static (string Name, string OldOwner, string NewOwner) ReadNameOwnerChange( Message message )
    {
        var reader = message.GetBodyReader( );

        return (reader.ReadString( ), reader.ReadString( ), reader.ReadString( ));
    }
}

file static class LocalNames
{
    internal const string Su = "su";
}
