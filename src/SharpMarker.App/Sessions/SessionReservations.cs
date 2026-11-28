using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed class SessionOwnership( string path, IDisposable lease ) : IDisposable
{
    private IDisposable? _lease = lease;

    internal string Path => path;

    public void Dispose( ) => Interlocked
        .Exchange( ref _lease, null )
        ?.Dispose( );
}

/// <summary>Worker-acquired leases stay with their completion until adoption or disposal; the active session's own path needs no second lease.</summary>
internal sealed class SessionReservations( string? activePath ) : IDisposable
{
    private readonly SessionLeases _leases = new( activePath );

    internal bool Reserve( string path ) => _leases.Reserve( path );

    internal SessionOwnership? Take( string? path ) => _leases.Take( path ) is { } lease ? new( path!, lease ) : null;

    public void Dispose( ) => _leases.Dispose( );
}
