using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpMarker.Config;

namespace SharpMarker.Services.Diagnostics;

/// <summary>Where a report comes from: the build of the process that writes it, and for Settings the overlay executable of its release.</summary>
public static class DoctorReadings
{
    public static double ProcessAgeMs( )
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess( );

        return (DateTime.UtcNow - process.StartTime.ToUniversalTime( )).TotalMilliseconds;
    }

    /// <summary>
    /// Settings runs <c>wayscriber --doctor --json</c> of its own release, which alone can list the compositor's Wayland globals and
    /// whose build is the one to report. Null when the release has no such executable or it did not answer with this schema.
    /// </summary>
    public static Task<DoctorReport?> ReadAsync( string companionDirectory, CancellationToken stop )
    {
        var reader = DoctorReportReader.Beside( companionDirectory, Environment.ProcessPath );

        return reader is null ? Task.FromResult<DoctorReport?>( null ) : reader.ReadAsync( stop );
    }

    public static Task<ReceivedCommandsReport> ClearCommandsAsync( CancellationToken stop ) =>
        DaemonCommandHistory.ReadAsync( new AppPaths( ).StateDirectory, true, stop );

    public static Task<FramePerformance> ReadPerformanceAsync( CancellationToken stop ) =>
        DaemonCommandHistory.ReadPerformanceAsync( new AppPaths( ).StateDirectory, stop );

    /// <summary>This process's build: its version and commit, platform, whether it is Native AOT, its runtime and executable.</summary>
    public static DoctorBuild ThisProcess( string? informationalVersion, string executable, string home )
    {
        var build = BuildInfo.Parse( informationalVersion );

        return new( build.Version, build.Revision, RuntimeInformation.RuntimeIdentifier, !RuntimeFeature.IsDynamicCodeSupported,
            RuntimeInformation.FrameworkDescription, PathProbe.Shown( executable, home ) );
    }
}
