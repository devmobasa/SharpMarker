using System.Collections.Immutable;
using SharpMarker.Config.Storage;

namespace SharpMarker.Interaction.Sessions;

/// <summary>A damaged copy shown for explicit deletion, with the file identity the user saw.</summary>
public sealed record DamagedSessionCopy( string Path, FileIdentity Identity );

/// <summary>Worker-read facts, never owner-thread I/O. A failed scan keeps its warning and allows no deletion.</summary>
public sealed record DamagedSessionCopies( string SessionPath, ImmutableArray<DamagedSessionCopy> Copies, bool ReadFailed = false )
{
    public static DamagedSessionCopies None { get; } = new( "", [] );

    public bool NeedsAttention => ReadFailed || !Copies.IsDefaultOrEmpty;
}
