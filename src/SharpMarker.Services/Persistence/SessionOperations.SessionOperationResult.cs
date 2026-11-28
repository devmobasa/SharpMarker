using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

public sealed record SessionOperationResult( ActiveSession? Active, SessionOperationError? Error = null )
{
    public bool Success => Active is not null && Error is null;

    public bool CleanupPending { get; init; }

    public bool ConflictCopy { get; init; }

    public SaveError? SaveError { get; init; }

    public LoadError? LoadError { get; init; }

    public bool CatalogueDeferred { get; init; }

    /// <summary>Whether <see cref="Active"/> is a session this operation made, rather than one saved or kept in its place.</summary>
    public bool Created { get; init; }
}
