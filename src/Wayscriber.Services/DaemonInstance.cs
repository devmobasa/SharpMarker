using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Foundation;

namespace Wayscriber.Services;

/// <summary>Request kind bytes accepted by the private activation endpoint; some kinds carry a bounded payload.</summary>
public enum DaemonControl : byte
{
    Show = ( byte ) 'S', Toggle = ( byte ) 'T', Stop = ( byte ) 'Q',

    /// <summary>A toggle that, when it shows the overlay, opens it frozen.</summary>
    ToggleFrozen = ( byte ) 'F',

    /// <summary>Turns passthrough on or off; a hidden overlay is shown with it on.</summary>
    TogglePassthrough = ( byte ) 'P',

    /// <summary>A held drawing key was pressed: draws while passing through until <see cref="DrawOff"/>. Carries the client's time.</summary>
    DrawOn = ( byte ) 'D',

    /// <summary>A held drawing key was released. Carries the client's time.</summary>
    DrawOff = ( byte ) 'U',

    /// <summary>Sticky drawing on or off while passing through.</summary>
    DrawToggle = ( byte ) 'W',

    /// <summary>One drawing action while passing through.</summary>
    DrawStroke = ( byte ) 'K',

    /// <summary>
    /// A new daemon asks for the profile. The holder saves and stops only when the compositor it was started in has ended; else it refuses.
    /// </summary>
    Yield = ( byte ) 'Y',

    /// <summary>Runs a bindable catalogue command, carried as a length-prefixed UTF-8 name.</summary>
    ExecuteCommand = ( byte ) 'C'
}

/// <summary>
/// One request from the activation endpoint. <see cref="ClientTime"/> is the sender's monotonic timestamp, read as it started, for the
/// held-drawing requests that carry one; zero for the others. CommandName carries a canonical name or the daemon-resolved region alias.
/// </summary>
public readonly record struct ControlRequest( DaemonControl Control, long ClientTime, string? CommandName = null )
{
    public const int MaximumCommandBytes = 64;

    /// <summary>Whether a request of this kind carries the client's time: an 8-byte payload after its command byte.</summary>
    public static bool CarriesTime( DaemonControl control ) => control is DaemonControl.DrawOn or DaemonControl.DrawOff;
}

/// <summary>A launch refused because another instance holds its state profile.</summary>
public sealed class DaemonAlreadyRunningException( string message ) : InvalidOperationException( message )
{
    public bool HasLaunchOverrides { get; init; }
}

public enum DaemonControlRefusal { ActiveOnly, Stopping }

/// <summary>A control request refused by the running instance.</summary>
public sealed class DaemonControlRefusedException( DaemonControlRefusal refusal, string message ) : InvalidOperationException( message )
{
    public DaemonControlRefusal Refusal { get; } = refusal;
}

/// <summary>One daemon per state profile. The stable lock inode is never removed while another process may use it.</summary>
public sealed class DaemonInstance : IDisposable
{
    internal const string LockFileName = "daemon.lock";

    internal const string ActivationSocketName = "activation.sock";

    public static string ActivationPath( string stateDirectory ) => Path.Combine( stateDirectory, ActivationSocketName );

    private static readonly TimeSpan ActivationCloseBudget = TimeSpan.FromSeconds( 2 );

    private readonly IDisposable _lease;

    private ActivationListener? _activation;

    private readonly string _stateDirectory;

    private DaemonInstance( string stateDirectory, IDisposable lease )
    {
        _stateDirectory = stateDirectory;
        _lease = lease;
    }

    public static DaemonInstance Acquire( string stateDirectory )
    {
        var instance = TryAcquireLease( stateDirectory );
        if ( instance is null )
        {
            throw new InvalidOperationException( "A Wayscriber daemon is already running in this state profile." );
        }

        return instance;
    }

    public static DaemonInstance? TryAcquireLease( string stateDirectory )
    {
        FileOperations.Durable.CreatePrivateDirectory( stateDirectory );

        var lease = NativeFiles.TryLock( Path.Combine( stateDirectory, LockFileName ) );

        return lease is null ? null : new( stateDirectory, lease );
    }

    public static DaemonInstance? TryAcquireLeaseOnce( string stateDirectory )
    {
        FileOperations.Durable.CreatePrivateDirectory( stateDirectory );

        var lease = NativeFiles.TryLockOnce( Path.Combine( stateDirectory, LockFileName ) );

        return lease is null ? null : new( stateDirectory, lease );
    }

    public static DaemonInstance? TryAcquire( string stateDirectory, bool daemon ) => Publish( TryAcquireLease( stateDirectory ), daemon );

    private static DaemonInstance? Publish( DaemonInstance? instance, bool daemon )
    {
        if ( instance is null )
        {
            return null;
        }

        using var guard = new FailureGuard<DaemonInstance>( instance );
        instance.BindActivation( daemon );
        instance._activation!.ListenForActiveInstance( );
        guard.Keep( );

        return instance;
    }

    /// <summary>Binds the endpoint after startup validation. Requests wait until the owner registers dispatch.</summary>
    public void BindActivation( bool daemon ) => _activation ??= new( _stateDirectory, daemon );

    public void RegisterControls( Action<DaemonControl> control, Action<Exception>? report = null ) =>
        RegisterRequests( request => control( request.Control ), report );

    /// <summary>Receives every request with its payload, such as a held-drawing request's client time.</summary>
    public void RegisterRequests( Action<ControlRequest> control, Action<Exception>? report = null, Action<CommandHistoryRequest>? diagnostics = null,
        Action<ControlRequest>? refused = null ) => _activation?.Ready( ( request, _ ) =>
    {
        control( request );

        return Task.FromResult( true );
    }, report, diagnostics, refused );

    /// <summary>
    /// Starts serving the owner. Ordinary requests report enqueue immediately, or return false if stopping.
    /// The callback must observe the deadline until the owner claims Stop. A claimed Stop is acknowledged after the endpoint closes.
    /// </summary>
    public void RegisterDispatch( Func<ControlRequest, ControlDispatchDeadline, Task<bool>> control, TimeProvider clock, Action<Exception>? report = null,
        Action<CommandHistoryRequest>? diagnostics = null, Action<ControlRequest>? refused = null,
        Func<RemoteCommandRequest, CancellationToken, Task<RemoteCommandReply>>? remote = null ) =>
        _activation?.Ready( control, report, diagnostics, refused, clock, remote );

    public static Task<RemoteCommandReply> RequestRemoteAsync( string stateDirectory, RemoteCommandRequest request, TimeProvider clock,
        CancellationToken stop, Action? pending = null ) =>
        ActivationListener.RequestRemoteAsync( stateDirectory, request, clock, stop, pending );

    public static DaemonInstance? AcquireOrActivate( string stateDirectory, bool daemon, bool active ) =>
        Publish( AcquireLeaseOrActivate( stateDirectory, active ), daemon );

    public static DaemonInstance? AcquireLeaseOrActivate( string stateDirectory, bool active, Action? waiting = null )
    {
        var instance = active ? TryAcquireLeaseOnce( stateDirectory ) : TryAcquireLease( stateDirectory );
        if ( instance is not null )
        {
            return instance;
        }

        if ( active )
        {
            try
            {
                if ( RequestControl( stateDirectory, DaemonControl.Show, 0, null, waiting ) )
                {
                    return null;
                }
            }
            catch ( InvalidOperationException error ) when ( error.InnerException is OperationCanceledException )
            {
                // The previous holder may have exited before its endpoint could answer. Retry the lock once.
                instance = TryAcquireLease( stateDirectory );
                if ( instance is not null )
                {
                    return instance;
                }

                throw;
            }

            // The previous holder released the profile before it could answer. Retry the lock once.
            instance = TryAcquireLease( stateDirectory );
            if ( instance is not null )
            {
                return instance;
            }
        }

        throw new DaemonAlreadyRunningException( "A Wayscriber instance is already running in this state profile." );
    }

    public static bool RequestShow( string stateDirectory ) => RequestControl( stateDirectory, DaemonControl.Show );

    /// <summary>Sends one request to the profile's lock holder and waits for its acknowledgement.</summary>
    /// <returns><see langword="false"/> without waiting when no instance holds the profile.</returns>
    /// <exception cref="InvalidOperationException">An active holder refused the request, or the holder did not answer in time.</exception>
    public static bool RequestControl( string stateDirectory, DaemonControl control, long clientTime = 0, string? commandName = null )
        => RequestControl( stateDirectory, control, clientTime, commandName, waiting: null );

    /// <summary>Sends one request. A supplied Stop reply budget starts once the client connects.</summary>
    public static bool RequestControl( string stateDirectory, DaemonControl control, long clientTime, string? commandName, TimeSpan? stopReplyBudget )
        => RequestControl( stateDirectory, control, clientTime, commandName, waiting: null, stopReplyBudget: stopReplyBudget );

    /// <summary>Observes a refused startup connection at its retry wait; tests use a nonblocking callback.</summary>
    internal static bool RequestControl( string stateDirectory, DaemonControl control, long clientTime, string? commandName, Action? waiting,
        TimeSpan? stopReplyBudget = null, TimeSpan? startupBudget = null )
    {
        try
        {
            if ( !Enum.IsDefined( control ) )
            {
                throw new ArgumentOutOfRangeException( nameof( control ) );
            }

            return ActivationListener.Request( stateDirectory, new( control, clientTime, commandName ), waiting, stopReplyBudget, startupBudget );
        }
        catch ( OperationCanceledException error )
        {
            if ( control == DaemonControl.ExecuteCommand )
            {
                throw new InvalidOperationException( $"The running {BuildInfo.ProductName} instance did not answer in time for command '{commandName}'.",
                    error );
            }

            throw new InvalidOperationException( $"The running {BuildInfo.ProductName} instance did not answer its activation request.", error );
        }
    }

    /// <summary>Closes the endpoint immediately and returns any listener work still finishing. The profile lease stays held.</summary>
    public Task? StopActivation( )
    {
        var activation = _activation;
        _activation = null;

        return activation?.Close( );
    }

    public void CloseActivation( TimeSpan? timeout = null ) => ShutdownWait.For( StopActivation( ), timeout ?? ActivationCloseBudget );

    public void Dispose( )
    {
        try
        {
            CloseActivation( );
        }
        finally
        {
            _lease.Dispose( );
        }
    }
}
