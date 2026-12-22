using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>What the host running the overlay tells it about itself: the commands it cannot run, and where it keeps its logs.</summary>
internal sealed class HostCapabilities
{
    internal Func<string, WorkerNoticeId?>? CaptureCommandRefusal { get; set; }

    internal string? LogFolder { get; set; }

    /// <summary>The notice for why the host cannot run the command, most often because it cannot capture; null when it can.</summary>
    internal WorkerNoticeId? CaptureRefusal( string command ) => CaptureCommandRefusal?.Invoke( command );
}
