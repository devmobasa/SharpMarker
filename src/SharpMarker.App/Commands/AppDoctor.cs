using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Diagnostics;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

/// <summary>
/// The diagnostics report as this executable sees it: its own build, this system's answers, and the Wayland globals the compositor
/// advertises. <c>--doctor</c> prints it and Copy debug info copies it; both only read.
/// </summary>
internal static class AppDoctor
{
    internal static Task<DoctorReport> BuildAsync( TimeProvider time, CancellationToken stop )
    {
        var paths = new AppPaths( );
        var config = new ConfigurationStore( paths )
            .Load( ).Config;

        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );
        var system = new DoctorSystem( paths, config, Environment.GetEnvironmentVariable, home, AppContext.BaseDirectory, ReadWaylandAsync );

        return DoctorReportBuilder.BuildAsync( Build( home ), system.Probes( ), time, DoctorReportBuilder.ProbeTimeout, stop );
    }

    internal static async Task<StatusCapabilities> CaptureCapabilitiesAsync( bool enabled, TimeProvider time, CancellationToken stop )
    {
        var (desktop, wayland, portals) = await DoctorSystem.ReadCaptureEnvironmentAsync( Environment.GetEnvironmentVariable, ReadWaylandAsync, time, stop )
            .ConfigureAwait( false );

        return StatusCapabilities.From( desktop, wayland, portals, enabled );
    }

    private static DoctorBuild Build( string home ) => DoctorReadings.ThisProcess( AppBuild.InformationalVersion, BindPrinter.Launcher( ), home );

    /// <summary>
    /// Without <c>WAYLAND_DISPLAY</c> the report says so rather than trying libwayland's default socket, which could belong to another
    /// session.
    /// </summary>
    private static Task<DoctorWayland> ReadWaylandAsync( CancellationToken stop )
    {
        if ( string.IsNullOrEmpty( Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.WAYLANDDISPLAY ) ) )
        {
            return Task.FromResult( new DoctorWayland( DoctorReach.Unset, null, [] ) );
        }

        var snapshot = WaylandGlobals.Read( null, DoctorReportBuilder.ProbeTimeout, stop );
        if ( !snapshot.Connected )
        {
            return Task.FromResult( new DoctorWayland( DoctorReach.Failed, snapshot.Error, [] ) );
        }

        var advertised = snapshot.Globals.ToDictionary( global => global.Interface, global => global.Version, StringComparer.Ordinal );

        return Task.FromResult( WaylandProtocolCatalog.Reached( WaylandGlobals.Bound, advertised ) );
    }
}
