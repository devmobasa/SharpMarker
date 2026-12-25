using System.Collections.Immutable;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed record RecoveriesFound( ImmutableArray<CatalogueEntry>? Entries, long? Revision = null ) : OwnerResult;

internal sealed record RecentSessionsFound( ImmutableArray<RecentSessionItem> Recent ) : OwnerResult;
