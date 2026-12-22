using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Config;

/// <summary>
/// The board templates and colour profiles that a read leaves out: each is one whole entry of an array, reported at its place, as
/// "boards.templates.2". A save keeps such an entry as it was written, while any other value that could not be used is reset by it.
/// </summary>
public static class UnusableEntries
{
    internal const string BoardTemplates = "boards.templates";

    internal const string RenderProfiles = RenderProfileNames.Section + "." + RenderProfileNames.ProfilesKey;

    /// <summary>The entry's place in its array, counted from zero, or none when the issue is not about a whole entry that was left out.</summary>
    public static int? Position( SettingsIssue issue )
    {
        ArgumentNullException.ThrowIfNull( issue );
        if ( issue.Error is not (SettingsError.InvalidValue or SettingsError.DuplicateKey) )
        {
            return null;
        }

        var end = issue.Key.LastIndexOf( '.' );
        if ( end < 0 || issue.Key[..end] is not (BoardTemplates or RenderProfiles) )
        {
            return null;
        }

        return int.TryParse( issue.Key.AsSpan( end + 1 ), NumberStyles.None, CultureInfo.InvariantCulture, out var position ) ? position : null;
    }

    /// <summary>The issues that are not about an entry that was left out, nor about a part of one.</summary>
    public static IEnumerable<SettingsIssue> Outside( ImmutableArray<SettingsIssue> issues )
    {
        var entries = issues
            .Where( issue => Position( issue ) is not null )
            .Select( issue => issue.Key )
            .ToHashSet( StringComparer.Ordinal );

        return issues.Where( issue => !entries.Contains( EntryOf( issue.Key ) ) );
    }

    /// <summary>The first three parts of a key, which name an entry when the key is at or below one.</summary>
    private static string EntryOf( string key ) => string.Join( '.', key.Split( '.' ).Take( 3 ) );
}
