using Wayscriber.Config.Storage;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Hosting;

public sealed class SessionOwnership( string path, IDisposable lease ) : IDisposable
{
    private IDisposable? _lease = lease;

    public string Path => path;

    public void Dispose( ) => Interlocked
        .Exchange( ref _lease, null )
        ?.Dispose( );
}

/// <summary>Worker-acquired leases stay with their completion until adoption or disposal; the active session's own path needs no second lease.</summary>
public sealed class SessionReservations( string? activePath, FileOperations? files = null ) : IDisposable
{
    private readonly SessionLeases _leases = new( activePath, files );

    public bool Reserve( string path ) => _leases.Reserve( path );

    public SessionOwnership? Take( string? path ) => _leases.Take( path ) is { } lease ? new( path!, lease ) : null;

    public void Dispose( ) => _leases.Dispose( );
}
