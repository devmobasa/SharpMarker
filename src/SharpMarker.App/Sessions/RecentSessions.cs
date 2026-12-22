using System.Collections.Immutable;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>The recent list as the session panel shows it; reading it waits for a file lock, so only workers do.</summary>
internal static class RecentSessions
{
    internal static ImmutableArray<RecentSessionItem> Read( SessionCatalogue catalogue ) =>
    [
        .. catalogue
            .Load( )
            .Entries.Select( item => new RecentSessionItem( item.Entry.DisplayName, item.Entry.Path, item.Missing ) { Id = item.Entry.Id } )
    ];
}
