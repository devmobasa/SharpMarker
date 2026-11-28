using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;

namespace SharpMarker.Services;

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
public sealed class DaemonAlreadyRunningException( string message ) : InvalidOperationException( message );

/// <summary>One daemon per state profile. The stable lock inode is never removed while another process may use it.</summary>
public sealed class DaemonInstance : IDisposable
{
    internal const string LockFileName = "daemon.lock";

    private readonly IDisposable _lease;

    private ActivationListener? _activation;

    private DaemonInstance( IDisposable lease ) => _lease = lease;

    public static DaemonInstance Acquire( string stateDirectory )
    {
        FileOperations.Durable.CreatePrivateDirectory( stateDirectory );
        var lease = NativeFiles.TryLock( Path.Combine( stateDirectory, LockFileName ) );
        if ( lease is null )
        {
            throw new InvalidOperationException( "A Wayscriber daemon is already running in this state profile." );
        }

        return new( lease );
    }

    public static DaemonInstance? TryAcquire( string stateDirectory, bool daemon )
    {
        FileOperations.Durable.CreatePrivateDirectory( stateDirectory );
        var lease = NativeFiles.TryLock( Path.Combine( stateDirectory, LockFileName ) );
        if ( lease is null )
        {
            return null;
        }

        using var guard = new FailureGuard<IDisposable>( lease );
        var instance = new DaemonInstance( lease ) { _activation = new( stateDirectory, daemon ) };
        guard.Keep( );

        return instance;
    }

    public void RegisterControls( Action<DaemonControl> control, Action<Exception>? report = null ) =>
        RegisterRequests( request => control( request.Control ), report );

    /// <summary>Receives every request with its payload, such as a held-drawing request's client time.</summary>
    public void RegisterRequests( Action<ControlRequest> control, Action<Exception>? report = null, Action<CommandHistoryRequest>? diagnostics = null,
        Action<ControlRequest>? refused = null ) =>
        _activation?.Ready( control, report, diagnostics, refused );

    public static DaemonInstance? AcquireOrActivate( string stateDirectory, bool daemon, bool active )
    {
        var instance = TryAcquire( stateDirectory, daemon );
        if ( instance is not null )
        {
            return instance;
        }

        if ( active )
        {
            try
            {
                if ( RequestShow( stateDirectory ) )
                {
                    return null;
                }
            }
            catch ( InvalidOperationException error ) when ( error.InnerException is OperationCanceledException )
            {
                // The previous holder may have exited before its endpoint could answer. Retry the lock once.
                instance = TryAcquire( stateDirectory, daemon );
                if ( instance is not null )
                {
                    return instance;
                }

                throw;
            }

            // The previous holder released the profile before it could answer. Retry the lock once.
            instance = TryAcquire( stateDirectory, daemon );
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
        => RequestControl( stateDirectory, control, clientTime, commandName, null );

    /// <summary>Observes a refused startup connection at its retry wait; tests use a nonblocking callback.</summary>
    internal static bool RequestControl( string stateDirectory, DaemonControl control, long clientTime, string? commandName, Action? waiting )
    {
        try
        {
            if ( !Enum.IsDefined( control ) )
            {
                throw new ArgumentOutOfRangeException( nameof( control ) );
            }

            return ActivationListener.Request( stateDirectory, new( control, clientTime, commandName ), waiting );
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

    public void Dispose( )
    {
        try
        {
            _activation?.Dispose( );
        }
        finally
        {
            _lease.Dispose( );
        }
    }
}
