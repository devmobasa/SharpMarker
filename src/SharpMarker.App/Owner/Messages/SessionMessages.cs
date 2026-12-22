using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed record SaveCompleted( long Version, SessionOperationResult Result ) : OwnerResult
{
    internal SessionReservations? Reservations { get; init; }

    /// <summary>The pending images the save was given, and how many installs had happened when it was.</summary>
    internal ImmutableDictionary<AssetId, byte[]> Sent { get; init; } = ImmutableDictionary<AssetId, byte[]>.Empty;

    internal long Installs { get; init; }

    internal DamagedSessionCopies DamagedCopies { get; init; } = DamagedSessionCopies.None;

    /// <summary>The recent list after a save that added a file to it; default when the panel's list still holds.</summary>
    internal ImmutableArray<RecentSessionItem> Recent { get; init; }

    internal SessionOwnership? TakeOwnership( ) => Reservations?.Take( Result.Active?.Path );

    public override void Dispose( )
    {
        Reservations?.Dispose( );
        Result.Active?.Value.Dispose( );
    }
}

/// <summary>
/// Which pending images a worker found that a snapshot no longer reaches, as of the installs it was given, for the session it was given:
/// <paramref name="Session"/> counts adoptions, so a check that a switch of session overtook changes nothing.
/// </summary>
internal sealed record PendingAssetsChecked( long Session, long Installs, ImmutableArray<AssetId> Unreached,
    SharpMarker.Domain.Session Observed ) : OwnerResult;

internal sealed record RecoveriesFound( ImmutableArray<CatalogueEntry>? Entries, long? Revision = null ) : OwnerResult;

internal sealed record RecentSessionsFound( ImmutableArray<RecentSessionItem> Recent ) : OwnerResult;
