using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

public sealed record SessionOperationResult( ActiveSession? Active, SessionOperationError? Error = null )
{
    public bool Success => Active is not null && Error is null;

    public bool CleanupPending { get; init; }

    /// <summary>The copy that keeps the drawing when its own file was changed elsewhere; none without such a conflict.</summary>
    public string? ConflictPath { get; init; }

    public bool ConflictCopy => ConflictPath is not null;

    public SaveError? SaveError { get; init; }

    public LoadError? LoadError { get; init; }

    /// <summary>The storage failure behind the error, handed on unchanged from the store that met it.</summary>
    public StorageFailure? Failure { get; init; }

    public bool CatalogueDeferred { get; init; }

    /// <summary>Whether <see cref="Active"/> is a session this operation made, rather than one saved or kept in its place.</summary>
    public bool Created { get; init; }
}
