using SharpMarker.Services.Processes;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Retains the Mac host's bounded, cancelable helper supervision. .NET cannot install its parent-exit kill on Darwin;
/// session cancellation and normal teardown still use the shared runner's process-tree cleanup.
/// </summary>
internal sealed class PreviewProcessRunner( IProcessRunner? inner = null ) : IProcessRunner
{
    private readonly IProcessRunner _inner = inner ?? new ProcessRunner( );

    public Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits,
        ReadOnlyMemory<byte>? input = null, CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
        IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            limits = limits with { Lifetime = ChildLifetime.SurviveParent };
        }

        return _inner.RunAsync( executable, arguments, limits, input, cancellationToken, ready, environment, feed );
    }
}
