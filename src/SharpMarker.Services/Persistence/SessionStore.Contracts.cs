using System.Collections.Immutable;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Services.Persistence;

public enum SaveError
{
    Locked, Conflict, InvalidExisting, MissingAsset, AssetLimit, InvalidDocument, Io, TooLarge,

    /// <summary>The file would be larger than the configured <c>session.maxFileSizeMb</c>, which is below the root limit.</summary>
    FileSizeCap
}

public sealed record SaveResult( StoredSession? Value, SaveError? Error = null )
{
    public bool Success => Value is not null && Error is null;

    public bool CleanupDeferred { get; init; }

    /// <summary>The original I/O exception, including its native error code, for diagnostics; never part of a stored session.</summary>
    public Exception? IoFailure { get; init; }
}
