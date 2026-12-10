using System.Diagnostics;
using System.Globalization;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// Whether this profile's daemon runs: the lock it holds is tested, never taken. The process holding it is found through its open
/// descriptors, which also give its start time.
/// </summary>
public static class DaemonProbe
{
    public static DoctorDaemon Read( string stateDirectory, TimeProvider time ) => Read( stateDirectory, time, DoctorNames.Proc );

    internal static DoctorDaemon Read( string stateDirectory, TimeProvider time, string processes )
    {
        var lockPath = Path.Combine( stateDirectory, DaemonInstance.LockFileName );
        if ( !IsHeld( lockPath ) )
        {
            return new( false, null, null );
        }

        var holder = Holder( processes, Resolved( lockPath ) );
        var uptime = holder is { } id ? Uptime( id, time ) : null;

        return new( true, holder, uptime );
    }

    private static bool IsHeld( string lockPath )
    {
        try
        {
            return NativeFiles.IsLocked( lockPath );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }

    private static string Resolved( string lockPath )
    {
        try
        {
            return NativeFiles.ResolvePath( lockPath );
        }
        catch ( IOException )
        {
            return Path.GetFullPath( lockPath );
        }
    }

    /// <summary>The first readable process with a descriptor open on the lock. Other users' processes cannot be read and are skipped.</summary>
    internal static int? Holder( string processes, string target )
    {
        foreach ( var directory in ProcessDirectories( processes ) )
        {
            if ( int.TryParse( Path.GetFileName( directory ), NumberStyles.None, CultureInfo.InvariantCulture, out var id ) &&
                 OpensFile( Path.Combine( directory, DoctorNames.ProcessDescriptors ), target ) )
            {
                return id;
            }
        }

        return null;
    }

    private static IEnumerable<string> ProcessDirectories( string processes )
    {
        try
        {
            return Directory.GetDirectories( processes );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return [];
        }
    }

    private static bool OpensFile( string descriptors, string target )
    {
        try
        {
            return Directory
                .EnumerateFileSystemEntries( descriptors )
                .Any( descriptor => LinkTarget( descriptor ) == target );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return false;
        }
    }

    private static string? LinkTarget( string descriptor )
    {
        try
        {
            return new FileInfo( descriptor ).LinkTarget;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    private static long? Uptime( int id, TimeProvider time )
    {
        try
        {
            using var process = Process.GetProcessById( id );
            var started = new DateTimeOffset( process.StartTime.ToUniversalTime( ), TimeSpan.Zero );

            return Math.Max( 0, ( long ) (time.GetUtcNow( ) - started).TotalSeconds );
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception )
        {
            return null;
        }
    }
}

/// <summary>The user service and desktop entry as Settings › Background reads them: their files, then systemd's state for the unit.</summary>
internal static class ServiceProbe
{
    internal static async Task<DoctorService> ReadAsync( IntegrationSetup setup, CancellationToken stop )
    {
        var unit = Inspect( ( ) => setup.InspectFile( setup.ServicePath ) );
        var entry = Inspect( setup.InspectDesktopEntry );
        try
        {
            var state = await setup
                .ReadServiceAsync( stop )
                .ConfigureAwait( false );

            return new( unit, entry, state.Enabled, state.Active, null );
        }
        catch ( IOException error )
        {
            return new( unit, entry, null, null, error.Message );
        }
    }

    /// <summary>A file setup refuses to inspect, such as a link, is reported as not managed by setup.</summary>
    private static SetupFileState Inspect( Func<SetupFileState> inspect )
    {
        try
        {
            return inspect( );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return SetupFileState.Unmanaged;
        }
    }
}
