namespace SharpMarker.Services.Processes;

/// <summary>
/// Runs a helper program and collects what it printed. <see cref="ProcessRunner"/> starts real processes; a service takes this port so
/// its tests can answer for the program instead of running a stand-in script.
/// </summary>
public interface IProcessRunner
{
    /// <param name="feed">Writes the helper's input as it is made, for input too large to hold; the input closes when it returns.</param>
    Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
        CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
        IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null );
}
