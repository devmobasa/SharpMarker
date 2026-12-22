using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

/// <summary>Worker-side file operations. Runtime generation checks and busy-state admission belong to Interaction.</summary>
/// <param name="reserveDestination">Keeps a canonical destination reserved until adoption or disposal; false refuses before reads or publication.</param>
/// <param name="policy">What the sessions this opens, creates or copies write when they are saved.</param>
public sealed partial class SessionOperations(
    FileOperations? files = null,
    TimeProvider? time = null,
    SessionCatalogue? catalogue = null,
    Func<string, bool>? reserveDestination = null,
    SessionStorePolicy? policy = null )
{
    /// <summary>
    /// The recent list that gets every conflict copy, also when these operations keep the session itself out of it: the user has never seen the
    /// copy's name, so nothing else leads back to it.
    /// </summary>
    public SessionCatalogue? Conflicts { get; init; }

    private readonly FileOperations _files = files ?? FileOperations.Durable;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private readonly SessionStorePolicy _policy = policy ?? SessionStorePolicy.Default;

    private sealed record SourceSnapshot( Dictionary<AssetId, string> Assets, string? Primary, string? Backup );
}
