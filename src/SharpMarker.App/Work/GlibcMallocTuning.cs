using System.Runtime.InteropServices;

namespace SharpMarker.App;

/// <summary>What <see cref="GlibcMallocTuning.FixMmapThreshold()"/> did to the process allocator.</summary>
public enum MallocTuningOutcome
{
    /// <summary>glibc accepted the fixed mmap threshold.</summary>
    Applied,

    /// <summary>glibc's <c>mallopt</c> returned an error; its dynamic threshold stays in effect.</summary>
    Rejected,

    /// <summary>
    /// The environment already sets glibc's mmap threshold (<c>MALLOC_MMAP_THRESHOLD_</c> or the
    /// <c>glibc.malloc.mmap_threshold</c> tunable), so Wayscriber leaves it to that setting.
    /// </summary>
    SetByEnvironment,

    /// <summary>The process does not use glibc, so nothing was changed.</summary>
    NotGlibc,

    /// <summary>Not a Linux process, so nothing was changed.</summary>
    NotLinux,
}

/// <summary>
/// Fixes glibc's malloc mmap threshold for the process so freed export rasters return to the
/// system instead of staying resident in malloc arenas.
/// </summary>
/// <remarks>
/// glibc starts with a 128 KiB mmap threshold and raises it after an mmapped block is freed, up
/// to 32 MiB on 64-bit systems. A native 3840 × 2160 BGRA raster (33,177,600 bytes) is below that
/// ceiling, so once the threshold has risen, freed rasters are recycled from the heap and settled
/// resident memory stays high. An explicit threshold also turns that dynamic adjustment off. Call
/// it once at startup, before large allocations; the setting applies to the whole process. A
/// threshold chosen in the environment always wins.
/// </remarks>
public static partial class GlibcMallocTuning
{
    /// <summary>
    /// Allocations of at least this size are mmapped, and unmapped when freed. 4 MiB is far below a
    /// native export raster (33,177,600 bytes for 3840 × 2160, 8,294,400 for 1920 × 1080), so freed
    /// rasters leave the process, and above the small, frequent allocations of drawing (paths,
    /// point lists, damage regions), which stay in the heap and are reused without page faults.
    /// </summary>
    public const int MmapThresholdBytes = 4 * 1024 * 1024;

    /// <summary>glibc's environment variable for the mmap threshold.</summary>
    public const string MmapThresholdVariable = "MALLOC_MMAP_THRESHOLD_";

    /// <summary>glibc's tunables environment variable, a colon-separated list of <c>name=value</c> pairs.</summary>
    public const string TunablesVariable = "GLIBC_TUNABLES";

    /// <summary>The glibc tunable that sets the mmap threshold.</summary>
    private const string MmapThresholdTunable = "glibc.malloc.mmap_threshold";

    /// <summary>glibc's <c>M_MMAP_THRESHOLD</c> parameter for <c>mallopt</c>.</summary>
    private const int MmapThresholdParameter = -3;

    /// <summary>
    /// glibc's shared-object name. Other C libraries do not provide it, so the call fails to bind
    /// there and is skipped. It is resolved at the first call, also in Native AOT builds.
    /// </summary>
    private const string GlibcLibrary = "libc.so.6";

    /// <summary>
    /// Sets glibc's mmap threshold to <see cref="MmapThresholdBytes"/>, unless the environment
    /// already sets it. Does nothing on other platforms or C libraries; the outcome is for the
    /// startup log.
    /// </summary>
    public static MallocTuningOutcome FixMmapThreshold( )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            return MallocTuningOutcome.NotLinux;
        }

        return FixMmapThreshold( Environment.GetEnvironmentVariable( MmapThresholdVariable ), Environment.GetEnvironmentVariable( TunablesVariable ), mallopt );
    }

    /// <summary>
    /// Applies the threshold through <paramref name="setOption"/> (glibc's <c>mallopt</c> in
    /// production) unless <paramref name="mmapThresholdVariable"/> or
    /// <paramref name="tunablesVariable"/> already sets it; then <paramref name="setOption"/> is
    /// not called.
    /// </summary>
    /// <param name="mmapThresholdVariable">The value of <see cref="MmapThresholdVariable"/>, or <see langword="null"/> when unset.</param>
    /// <param name="tunablesVariable">The value of <see cref="TunablesVariable"/>, or <see langword="null"/> when unset.</param>
    /// <param name="setOption"><c>mallopt(parameter, value)</c>; returns 1 on success.</param>
    internal static MallocTuningOutcome FixMmapThreshold( string? mmapThresholdVariable, string? tunablesVariable, Func<int, int, int> setOption )
    {
        if ( mmapThresholdVariable is not null || SetsMmapThreshold( tunablesVariable ) )
        {
            return MallocTuningOutcome.SetByEnvironment;
        }

        try
        {
            return setOption( MmapThresholdParameter, MmapThresholdBytes ) == 1 ? MallocTuningOutcome.Applied : MallocTuningOutcome.Rejected;
        }
        catch ( DllNotFoundException )
        {
            return MallocTuningOutcome.NotGlibc;
        }
        catch ( EntryPointNotFoundException )
        {
            return MallocTuningOutcome.NotGlibc;
        }
    }

    /// <summary>Whether a <c>GLIBC_TUNABLES</c> value names the mmap threshold tunable.</summary>
    private static bool SetsMmapThreshold( string? tunables )
    {
        if ( tunables is null )
        {
            return false;
        }

        foreach ( var entry in tunables.Split( ':' ) )
        {
            var separator = entry.IndexOf( '=' );
            var name = separator < 0 ? entry : entry[..separator];
            if ( name == MmapThresholdTunable )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>glibc <c>int mallopt(int param, int value)</c>; returns 1 on success and 0 on error.</summary>
    [LibraryImport( GlibcLibrary, EntryPoint = LocalNames.Mallopt )]
    private static partial int mallopt( int parameter, int value );
}

file static class LocalNames
{
    internal const string Mallopt = "mallopt";
}
