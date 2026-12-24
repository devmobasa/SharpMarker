using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>
/// What every owner collaborator is given: the controller, the function that posts a result to the owner thread, the operation workers,
/// the background jobs, the log, the clock, the profile's paths, the launch options and the application that owns it. Any thread may post,
/// and a result posted after the queue closed is disposed. Collaborators run on the owner thread only, so they share the rest without locks.
/// </summary>
internal sealed record OwnerContext(
    InteractionController Controller,
    Action<OwnerResult> Post,
    OperationWorkers Workers,
    OwnerJobs Jobs,
    ILogger Logger,
    TimeProvider Time,
    AppPaths Paths,
    LaunchOptions Launch,
    IOwnerHost Host )
{
    internal CaptureRecents Captures { get; } = new( Paths );
}
