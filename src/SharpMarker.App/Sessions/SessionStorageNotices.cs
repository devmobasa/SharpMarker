using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>
/// The notices the overlay shows for what storage reports about a session it opened or saved: a page over the shape limit, and an image
/// folder past the size warning. Storage reports the facts; the warning size and the wording are the overlay's.
/// </summary>
internal static class SessionStorageNotices
{
    private const long BytesPerMiB = 1024 * 1024;

    /// <summary>The size of a session's image folder from which the overlay warns how much space its images take.</summary>
    private const long AssetWarningMiB = 512;

    /// <summary>The warning for an image folder of at least <see cref="AssetWarningMiB"/>; none below it, or without a session.</summary>
    internal static WorkerNotice? Storage( StoredSession? stored ) => stored?.AssetBytes >= AssetWarningMiB * BytesPerMiB
        ? new SessionStorageWarningNotice( AssetWarningMiB, stored.AssetBytes / BytesPerMiB, stored.AssetsDir )
        : null;

    /// <summary>The explanation for a page opened over the shape limit; none for a page within it, or without a session.</summary>
    internal static WorkerNotice? ShapeLimit( StoredSession? stored ) =>
        stored?.ShapesOverLimit is { } over ? new SessionShapesOverLimitNotice( over.Limit, over.Count ) : null;
}
