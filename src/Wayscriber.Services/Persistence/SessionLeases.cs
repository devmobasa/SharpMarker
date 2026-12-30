using Wayscriber.Config.Storage;

namespace Wayscriber.Services.Persistence;

/// <summary>
/// The live-session leases an operation takes, each canonical path once, so no running Wayscriber opens a session it changes. They are
/// held until the operation hands one on or ends. A path the caller already holds is admitted without a second lease.
/// </summary>
public sealed class SessionLeases( string? held = null, FileOperations? files = null ) : IDisposable
{
    private readonly Dictionary<string, IDisposable> _leases = new( StringComparer.Ordinal );

    private readonly FileOperations _files = files ?? FileOperations.Durable;

    /// <summary>Leases <paramref name="path"/>, or finds it leased already; false while another instance holds it.</summary>
    public bool Reserve( string path )
    {
        var canonical = SessionStore.ResolvePath( path );
        if ( canonical == held || _leases.ContainsKey( canonical ) )
        {
            return true;
        }

        var lease = SessionStore.TryAcquireOwnership( canonical, _files );
        if ( lease is null )
        {
            return false;
        }

        _leases.Add( canonical, lease );

        return true;
    }

    /// <summary>Hands the lease of a canonical path on; the caller then owns it, and these leases no longer do.</summary>
    public IDisposable? Take( string? path ) => path is not null && _leases.Remove( path, out var lease ) ? lease : null;

    public void Dispose( )
    {
        foreach ( var lease in _leases.Values )
        {
            lease.Dispose( );
        }

        _leases.Clear( );
    }
}
