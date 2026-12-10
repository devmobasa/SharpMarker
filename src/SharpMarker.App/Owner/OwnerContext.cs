using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>
/// What every owner collaborator is given: the controller, the completion queue its workers post to, the operation workers, the log, the
/// clock, the profile's paths, the launch options and the application that owns it. Collaborators run on the owner thread only, so they
/// share these without locks.
/// </summary>
internal sealed record OwnerContext(
    InteractionController Controller,
    OwnerCompletionQueue<OwnerResult> Completions,
    OperationWorkers Workers,
    ILogger Logger,
    TimeProvider Time,
    AppPaths Paths,
    LaunchOptions Launch,
    IOwnerHost Host )
{
    internal CaptureRecents Captures { get; } = new( Paths );
}
