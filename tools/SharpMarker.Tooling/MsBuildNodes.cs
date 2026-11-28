namespace SharpMarker.Tooling;

/// <summary>
/// The worker-node limit an MSBuild invocation this tooling starts needs. Inside a sandbox's PID namespace an out-of-process MSBuild node
/// aborts while it binds <c>/tmp/MSBuild{pid}</c> with the namespace's pid, and the build waits 30 s for each node it spawns, so a build there
/// stays in one process. Elsewhere a build keeps every core, as <c>tools/check-ci.sh</c> does.
/// </summary>
public static class MsBuildNodes
{
    /// <summary><c>-m:1</c> inside a nested PID namespace; nothing in the initial one, or where there is no <c>/proc</c>.</summary>
    public static IReadOnlyList<string> Arguments { get; } = IsNested( PidNamespace( ) ) ? [CliOptions.M1] : [];

    /// <summary>
    /// Whether a <c>/proc/self/ns/pid</c> link names a PID namespace other than the initial one, whose inode the kernel fixes at 4026531836.
    /// A sandbox that mounts its own <c>/proc</c> shows one number in its NSpid line, so that line cannot tell.
    /// </summary>
    internal static bool IsNested( string? link ) => link is not null && link != LocalNames.InitialPidNamespace;

    private static string? PidNamespace( )
    {
        try
        {
            return new FileInfo( LocalNames.ProcSelfNsPid ).LinkTarget;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }
}

file static class LocalNames
{
    internal const string InitialPidNamespace = "pid:[4026531836]";

    internal const string ProcSelfNsPid = "/proc/self/ns/pid";
}
