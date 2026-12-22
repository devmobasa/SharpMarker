namespace SharpMarker.App;

internal static class CliExit
{
    internal const int Done = 0;

    internal const int Failed = 1;

    internal const int Usage = 2;

    internal const int NotFound = 3;

    /// <summary>
    /// Wayscriber stopped as it was asked to, but its session was not saved where it belongs or its cleanup did not finish. The service unit
    /// does not start the daemon again for it: a restart cannot mend that, and the user asked for the stop.
    /// </summary>
    internal const int StoppedWithProblems = 4;

    internal const int AlreadyRunning = 75;
}
