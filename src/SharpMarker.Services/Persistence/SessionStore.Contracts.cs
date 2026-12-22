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

    /// <summary>The storage failure behind the error, with its exception and native code; never part of a stored session.</summary>
    public StorageFailure? Failure { get; init; }
}
