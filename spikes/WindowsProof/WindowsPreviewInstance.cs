using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.WindowsProof;

internal enum PreviewActivation : byte
{
    Present = 0,
    ShowControls = 1,
    OpenSettings = 2
}

[SupportedOSPlatform( "windows" )]
internal readonly record struct PreviewInstanceScope( string LeasePath, string PipeName, uint SessionId )
{
    internal static PreviewInstanceScope ForProfile( string profile )
    {
        using var identity = WindowsIdentity.GetCurrent( );
        using var process = Process.GetCurrentProcess( );

        return Create( NativeFiles.ResolvePath( profile ), identity.User!.Value, checked(( uint ) process.SessionId) );
    }

    internal static PreviewInstanceScope Create( string canonicalProfile, string userSid, uint session )
    {
        var scope = FormattableString.Invariant( $"{userSid}\n{session}\n{canonicalProfile.ToUpperInvariant( )}" );
        var hash = Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( scope ) ) );
        var lease = Path.Combine( canonicalProfile, $"preview-owner-{hash}.lock" );

        return new( lease, $"Wayscriber.WindowsPreview.{hash}", session );
    }
}

/// <summary>Own one admitted profile and serve its activation requests in the current Windows session.</summary>
[SupportedOSPlatform( "windows" )]
internal sealed class WindowsPreviewInstance( IDisposable lease, PreviewInstanceScope scope, Func<NamedPipeServerStream>? listen = null ) : IDisposable
{
    private readonly CancellationTokenSource _shutdown = new( );

    private Task? _serving;

    /// <summary>Elect an owner or deliver the request before Avalonia starts. The profile is already admitted by the caller.</summary>
    internal static Task<WindowsPreviewInstance?> JoinAsync( PreviewInstanceScope scope, PreviewActivation activation, CancellationToken stop = default ) =>
        JoinAsync( scope, token => ForwardAsync( scope, activation, token ), stop );

    /// <param name="forward">Delivers the request to the running owner; tests stand in for its pipe with it.</param>
    internal static async Task<WindowsPreviewInstance?> JoinAsync( PreviewInstanceScope scope, Func<CancellationToken, Task<bool>> forward,
        CancellationToken stop )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( OwnerWait );
        try
        {
            while ( true )
            {
                deadline.Token.ThrowIfCancellationRequested( );
                // An owner holds the lease while it runs, so a launch tries it once and then hands its request to that owner.
                var ownership = NativeFiles.TryLockOnce( scope.LeasePath );
                if ( ownership is not null )
                {
                    return new( ownership, scope );
                }

                if ( await forward( deadline.Token ).ConfigureAwait( false ) )
                {
                    return null;
                }

                await Task.Delay( RetryDelay, deadline.Token ).ConfigureAwait( false );
            }
        }
        catch ( OperationCanceledException ) when ( deadline.IsCancellationRequested && !stop.IsCancellationRequested )
        {
            throw new IOException( $"The running {BuildInfo.ProductName} did not accept the profile activation request. Close it and try again." );
        }
    }

    private static async Task<bool> ForwardAsync( PreviewInstanceScope scope, PreviewActivation activation, CancellationToken stop )
    {
        using var client = new NamedPipeClientStream( ".", scope.PipeName, PipeDirection.InOut, SecureAsync, TokenImpersonationLevel.Identification );
        try
        {
            await client.ConnectAsync( ConnectMilliseconds, stop ).ConfigureAwait( false );
            if ( !NativeMethods.GetNamedPipeServerSessionId( client.SafePipeHandle, out var session ) || session != scope.SessionId )
            {
                return false;
            }

            using var exchange = CancellationTokenSource.CreateLinkedTokenSource( stop );
            exchange.CancelAfter( ExchangeWait );
            byte[] request = [ProtocolVersion, ( byte ) activation];
            await client.WriteAsync( request, exchange.Token ).ConfigureAwait( false );
            await client.ReadExactlyAsync( request, exchange.Token ).ConfigureAwait( false );

            return request[0] == ProtocolVersion && request[1] == Accepted;
        }
        catch ( Exception error ) when ( error is IOException or TimeoutException or UnauthorizedAccessException ||
                                       error is OperationCanceledException && !stop.IsCancellationRequested )
        {
            // A departing owner may have disconnected. The next attempt can elect its replacement.
            return false;
        }
    }

    internal Task StartAccepting( Action<PreviewActivation> activate )
    {
        if ( _serving is not null )
        {
            throw new InvalidOperationException( "Preview activation is already waiting for requests." );
        }

        return _serving = ServeAsync( activate );
    }

    private async Task ServeAsync( Action<PreviewActivation> activate )
    {
        var stop = _shutdown.Token;
        while ( !stop.IsCancellationRequested )
        {
            // Hold the owner lease while replacing the listening pipe after every connection, including incomplete requests.
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = Listen( );
                await pipe.WaitForConnectionAsync( stop ).ConfigureAwait( false );
                await HandleAsync( pipe, activate, stop ).ConfigureAwait( false );
            }
            catch ( Exception error ) when ( pipe is null && error is IOException or UnauthorizedAccessException )
            {
                // An earlier owner's instance may still be closing after a crash, or another process may hold the name for now.
                await Task.Delay( ListenRetryDelay, stop ).ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
            }
            catch ( Exception error ) when ( error is IOException or OperationCanceledException )
            {
                // A client can leave at any point, or send less than one request.
            }
            finally
            {
                pipe?.Dispose( );
            }
        }
    }

    /// <summary>The next listening pipe instance, opened by <c>listen</c> when a test stands in for the named pipe.</summary>
    private NamedPipeServerStream Listen( ) =>
        listen?.Invoke( ) ?? new NamedPipeServerStream( scope.PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, SecureAsync );

    private async Task HandleAsync( NamedPipeServerStream pipe, Action<PreviewActivation> activate, CancellationToken stop )
    {
        if ( !NativeMethods.GetNamedPipeClientSessionId( pipe.SafePipeHandle, out var session ) || session != scope.SessionId )
        {
            return;
        }

        using var exchange = CancellationTokenSource.CreateLinkedTokenSource( stop );
        exchange.CancelAfter( ExchangeWait );
        var request = new byte[2];
        await pipe.ReadExactlyAsync( request, exchange.Token ).ConfigureAwait( false );
        if ( request[0] != ProtocolVersion || request[1] > ( byte ) PreviewActivation.OpenSettings )
        {
            return;
        }

        exchange.Token.ThrowIfCancellationRequested( );
        if ( request[1] != ( byte ) PreviewActivation.Present )
        {
            activate( ( PreviewActivation ) request[1] );
        }

        request[1] = Accepted;
        await pipe.WriteAsync( request, exchange.Token ).ConfigureAwait( false );
        // Let the client read the acknowledgement before retiring this pipe instance.
        _ = await pipe.ReadAsync( request.AsMemory( 0, 1 ), exchange.Token ).ConfigureAwait( false );
    }

    public void Dispose( )
    {
        _shutdown.Cancel( );
        try
        {
            _serving?.GetAwaiter( ).GetResult( );
        }
        finally
        {
            lease.Dispose( );
            _shutdown.Dispose( );
        }
    }

    private const PipeOptions SecureAsync = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    private const int ConnectMilliseconds = 150;

    private const byte ProtocolVersion = 1;

    private const byte Accepted = 0x80;

    private static readonly TimeSpan OwnerWait = TimeSpan.FromSeconds( 10 );

    private static readonly TimeSpan ExchangeWait = TimeSpan.FromSeconds( 1 );

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds( 40 );

    /// <summary>How long the owner waits before it opens its pipe again after Windows refused it; launches keep trying meanwhile.</summary>
    private static readonly TimeSpan ListenRetryDelay = TimeSpan.FromMilliseconds( 100 );
}
