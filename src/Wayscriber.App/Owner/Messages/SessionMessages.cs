using System.Collections.Immutable;
using Wayscriber.Interaction.Sessions;
using Wayscriber.Services.Persistence;

namespace Wayscriber.App;

internal sealed record RecoveriesFound( ImmutableArray<CatalogueEntry>? Entries, long? Revision = null ) : OwnerResult;

internal sealed record RecentSessionsFound( ImmutableArray<RecentSessionItem> Recent ) : OwnerResult;
