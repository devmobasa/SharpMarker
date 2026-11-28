using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// What a save needs from a root file beside it: whether it reads, and if so its revision, session, image folder, image table and the images
/// it holds. Recorded when this process writes a root or reads one whole, and trusted while the file keeps its identity, so a save decodes
/// only a root that another writer changed.
/// </summary>
internal sealed record RootFacts(
    LoadError? Error,
    long Revision,
    Guid SessionId,
    string? AssetsDir,
    IReadOnlySet<AssetId> Assets,
    IReadOnlySet<AssetId> Reachable )
{
    private static readonly IReadOnlySet<AssetId> NoAssets = new HashSet<AssetId>( );

    internal static RootFacts Missing { get; } = new( LoadError.NotFound, 0, Guid.Empty, null, NoAssets, NoAssets );

    internal bool Success => Error is null;

    /// <summary>The file these facts were last seen in; none until they are recorded.</summary>
    internal FileIdentity? Identity { get; init; }

    /// <summary>The facts of a root that does not read, for <paramref name="error"/>.</summary>
    internal static RootFacts Unreadable( LoadError error ) => new( error, 0, Guid.Empty, null, NoAssets, NoAssets );

    /// <summary>The facts of a root a save wrote, from the session it encoded.</summary>
    internal static RootFacts Written( Session written, long revision, string assetsDir, IReadOnlySet<AssetId> reached ) =>
        new( null, revision, written.Info.Id, assetsDir, written.Document.Assets.Keys.ToHashSet( ), reached );
}
