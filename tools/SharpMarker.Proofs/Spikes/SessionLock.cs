using ExtSessionLock;
using Wayland;

namespace SharpMarker.Proofs.Spikes;

/// <summary>
/// P0's minimal ext-session-lock client. A successful locked event means the compositor blocks normal clients and blanks its outputs,
/// even without lock surfaces. Every request uses the explicitly supplied private socket; no default display is consulted.
/// </summary>
internal sealed class SessionLock : IDisposable, WlRegistry.IEvents, ExtSessionLockV1.IEvents
{
    private readonly PrivateWayland _connection;

    private ExtSessionLockManagerV1? _manager;

    private ExtSessionLockV1? _session;

    private bool _locked;

    private bool _finished;

    public static int Run( string socket )
    {
        using ( Acquire( socket ) )
        {
            Console.WriteLine( "locked" );
            Proof.Require( Console.ReadLine( ) == LocalNames.Unlock, "The lock fixture expected its unlock command." );
        }

        Console.WriteLine( "unlocked" );

        return 0;
    }

    private SessionLock( string socket )
    {
        _connection = new PrivateWayland( socket, this );
    }

    private static SessionLock Acquire( string socket )
    {
        var client = new SessionLock( socket );
        try
        {
            client._connection.Roundtrip( );
            var manager = client._manager ?? throw new ProofFailure( "The private compositor has no ext-session-lock manager." );
            client._session = manager.Lock( );
            client._session.Events = client;
            var started = System.Diagnostics.Stopwatch.GetTimestamp( );
            while ( client is { _locked: false, _finished: false } && System.Diagnostics.Stopwatch.GetElapsedTime( started ) < TimeSpan.FromSeconds( 7 ) )
            {
                client._connection.Roundtrip( );
                Thread.Sleep( 10 );
            }

            Proof.Require( client._locked, "The private compositor refused the session lock." );

            return client;
        }
        catch
        {
            client.Dispose( );

            throw;
        }
    }

    public void Dispose( )
    {
        try
        {
            if ( _locked )
            {
                _session?.UnlockAndDestroy( );
                _locked = false;
                _connection.Roundtrip( );
            }
            else
            {
                _session?.Destroy( );
            }

            _manager?.Destroy( );
        }
        finally
        {
            _connection.Dispose( );
        }
    }

    void WlRegistry.IEvents.OnGlobal( uint name, string @interface, uint version )
    {
        if ( @interface == LocalNames.ExtSessionLockManagerV1 )
        {
            // Both the compiled and advertised manager version are 1 in this protocol.
            _manager = _connection.Registry.Bind( name, ExtSessionLockManagerV1.BindFactory, 1 );
        }
    }

    void WlRegistry.IEvents.OnGlobalRemove( uint name )
    {
    }

    void ExtSessionLockV1.IEvents.OnLocked( ) => _locked = true;

    void ExtSessionLockV1.IEvents.OnFinished( ) => _finished = true;
}

file static class LocalNames
{
    internal const string ExtSessionLockManagerV1 = "ext_session_lock_manager_v1";

    internal const string Unlock = "unlock";
}
