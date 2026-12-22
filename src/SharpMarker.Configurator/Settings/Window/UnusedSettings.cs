using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// What the settings file holds that Settings could not use, in the save bar's words: a row for each value or entry, and what a save does
/// with them. They come from the document, not from its status, so they stay until a save or a read of the file.
/// </summary>
internal static class UnusedSettings
{
    internal static IEnumerable<SaveProblem> Problems( ConfigurationDocument document, ConfiguratorText text ) =>
    [
        .. document.UnusedValues.Select( issue => ValueProblem( issue, text ) ),
        .. document.UnusedEntries.Select( issue => EntryProblem( issue, text ) )
    ];

    internal static IEnumerable<string> Notes( ConfigurationDocument document, ConfiguratorText text )
    {
        if ( document.UnusedValues.Length is > 0 and var values )
        {
            yield return text.Documents.UnusedValues( values );
        }

        if ( document.UnusedEntries.Length is > 0 and var entries )
        {
            yield return text.Documents.UnusedEntries( entries, Path.GetFileName( document.WritePath ) );
        }
    }

    /// <summary>The status without the issues that have a row, so that nothing is said twice; an unknown key, for one, has none.</summary>
    internal static DocumentStatus WithoutProblems( DocumentStatus status )
    {
        if ( status.Kind != DocumentStatusKind.LoadedWithIssues )
        {
            return status;
        }

        var others = status.ConfigIssues.RemoveAll( HasRow );

        return others.IsEmpty ? new( DocumentStatusKind.Loaded ) : status with { ConfigIssues = others };
    }

    private static bool HasRow( ConfigIssue issue ) =>
        issue.Key is { } key && (issue.Error == SettingsError.InvalidValue || UnusableEntries.Position( new( key, issue.Error ) ) is not null);

    private static SaveProblem ValueProblem( SettingsIssue issue, ConfiguratorText text )
    {
        var (section, key) = Place( issue );
        var label = key.Length == 0 ? SettingsCatalog.Title( section, text ) : SettingRowBuilder.Label( section, key, text );

        return new( text.Documents.Issue( label, text.Documents.Notices.Error( issue.Error ) ), section, key, StopsSave: false );
    }

    private static SaveProblem EntryProblem( SettingsIssue issue, ConfiguratorText text )
    {
        var (section, key) = Place( issue );
        var entry = text.Documents.Entry( SettingsCatalog.Title( section, text ), UnusableEntries.Position( issue )!.Value + 1 );
        var problem = issue.Error == SettingsError.DuplicateKey ? text.Documents.RepeatedEntry : text.Documents.Notices.Error( issue.Error );

        return new( text.Documents.Issue( entry, problem ), section, key, StopsSave: false );
    }

    /// <summary>The section and the setting an issue is in; a part of a setting's value counts as the setting.</summary>
    private static (string Section, string Key) Place( SettingsIssue issue )
    {
        var parts = issue.Key.Split( ConfiguratorFieldNames.Separator );

        return (parts[0], parts.ElementAtOrDefault( 1 ) ?? "");
    }
}
