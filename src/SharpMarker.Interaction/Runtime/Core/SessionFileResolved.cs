using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The removed entry's original facts and position; Undo never opens or edits its session file.</summary>
public sealed record RecentSessionRestore( Guid Id, string Name, string Path, DateTimeOffset CreatedUtc,
    DateTimeOffset? LastOpenedUtc, DateTimeOffset? LastSavedUtc, int Index )
{
    public Guid Revision { get; init; }
}

/// <summary>With Adopt and no Session, acknowledges a stored revision without replacing the live drawing or view.</summary>
public sealed record SessionFileResolved( Session? Session, bool Adopt, bool Success, string Notice )
{
    public WorkerNotice? FailureFeedback { get; init; }

    public RecentSessionRestore? Forgotten { get; init; }

    public string? RecoveryPath { get; init; }

    /// <summary>Whether the session is a new one, its pen as the configuration and the board it opens on give it.</summary>
    public bool Created { get; init; }
}
