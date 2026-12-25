using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>The search results page, its sidebar of scopes and the way back from an opened result.</summary>
public sealed partial class SettingsSearchText
{
    public required string Title { get; init; }

    public required string Hint { get; init; }

    public required string Unbound { get; init; }

    public required string TemplateCaption { get; init; }

    /// <summary>The first scope in the search sidebar, which shows every result.</summary>
    public required string AllResults { get; init; }

    /// <summary>The accessible name of the search sidebar's list of scopes.</summary>
    public required string Scopes { get; init; }

    /// <summary>The button above an opened result's page.</summary>
    public required string BackToResults { get; init; }

    /// <summary>The Back button's tooltip, which names the keys.</summary>
    public required string BackHelp { get; init; }

    public required string EmptyFormat { get; init; }

    public required string OneResultOneSectionFormat { get; init; }

    public required string OneResultManySectionsFormat { get; init; }

    public required string ManyResultsOneSectionFormat { get; init; }

    public required string ManyResultsManySectionsFormat { get; init; }

    public required string GroupTitleFormat { get; init; }

    public required string ResultNameFormat { get; init; }

    public required string ChordSeparator { get; init; }

    public required string TemplateDescriptionFormat { get; init; }

    public required string CommandDescriptionFormat { get; init; }

    public required string ChangedCommandDescriptionFormat { get; init; }

    public required string OneScopeNameFormat { get; init; }

    public required string ManyScopeNameFormat { get; init; }

    public required string OneScopeSummaryFormat { get; init; }

    public required string ManyScopeSummaryFormat { get; init; }

    public string Empty( string query ) => string.Format( CultureInfo.InvariantCulture, EmptyFormat, query );

    public string Summary( int results, int sections )
    {
        if ( results == 0 )
        {
            return "";
        }

        var template = SelectSummary( results, sections );

        return string.Format( CultureInfo.InvariantCulture, template, results, sections );
    }

    public string GroupTitle( string title, int count ) => string.Format( CultureInfo.InvariantCulture, GroupTitleFormat, title, count );

    public string ResultName( string label, string section ) => string.Format( CultureInfo.InvariantCulture, ResultNameFormat, label, section );

    public string Chords( ImmutableArray<string> chords ) => chords.IsDefaultOrEmpty ? Unbound : string.Join( ChordSeparator, chords );

    public string TemplateDescription( string id ) => string.Format( CultureInfo.InvariantCulture, TemplateDescriptionFormat, id );

    public string CommandDescription( string category, string chords ) =>
        string.Format( CultureInfo.InvariantCulture, CommandDescriptionFormat, category, chords );

    public string ChangedCommandDescription( string category, string chords, string defaults ) =>
        string.Format( CultureInfo.InvariantCulture, ChangedCommandDescriptionFormat, category, chords, defaults );

    /// <summary>The accessible name of a scope: its title and how many results it holds.</summary>
    public string ScopeName( string title, int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? OneScopeNameFormat : ManyScopeNameFormat, title, count );

    /// <summary>The results' summary while a scope limits them, such as "Drawing · 3 results".</summary>
    public string ScopeSummary( string title, int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? OneScopeSummaryFormat : ManyScopeSummaryFormat, title, count );

    private string SelectSummary( int results, int sections )
    {
        if ( results == 1 )
        {
            return sections == 1 ? OneResultOneSectionFormat : OneResultManySectionsFormat;
        }

        return sections == 1 ? ManyResultsOneSectionFormat : ManyResultsManySectionsFormat;
    }
}
