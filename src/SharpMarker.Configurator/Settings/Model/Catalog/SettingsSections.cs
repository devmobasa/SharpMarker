using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The sidebar's order: sections under headings. A section the list does not name, such as one a later version adds to the
/// configuration, follows the named groups under its own heading, so no page is ever left out of the sidebar.
/// </summary>
internal static class SettingsSections
{
    /// <summary>A heading and the section ids under it, in sidebar order.</summary>
    internal sealed record Group( string Id, ImmutableArray<string> Sections );

    /// <summary>Configuration sections hosted on another section's page, in their order below its own rows.</summary>
    private static readonly Dictionary<string, string[]> Embedded = new( StringComparer.Ordinal )
    {
        [LocalNames.Tablet] = [TouchNames.Section]
    };

    /// <summary>The named groups. Adding a section to a group, or a group to the list, is the whole change a new page needs.</summary>
    internal static readonly ImmutableArray<Group> Groups =
    [
        new( UiLanguageNames.Section, [UiLanguageNames.Section] ),
        new( SettingsGroupIds.Overlay,
            [LocalNames.Overlay, LocalNames.Toolbar, LocalNames.ClickHighlight, LocalNames.InputHud, LocalNames.Passthrough, RenderProfileNames.Section] ),
        new( SettingsGroupIds.Drawing, [LocalNames.Drawing, LocalNames.Tablet, LocalNames.Presets, LocalNames.Boards] ),
        new( SettingsGroupIds.Output, [LocalNames.Capture, LocalNames.Pdf] ),
        new( SettingsGroupIds.Shortcuts, [LocalNames.Keybindings] ),
        new( SettingsGroupIds.System, [LocalNames.Session, LocalNames.Daemon, LocalNames.Background, LocalNames.Performance, LocalNames.Logging,
            ConfiguratorSections.Diagnostics, ConfiguratorSections.WhatsNew] )
    ];

    /// <summary>The configuration sections and the pages with no configuration section of their own.</summary>
    internal static List<string> Available( ) =>
    [
        .. SettingsJson.Sections.Where( section => PageOf( section ) == section ),
        ConfiguratorSections.Background,
        ConfiguratorSections.Presets,
        ConfiguratorSections.Diagnostics,
        ConfiguratorSections.WhatsNew
    ];

    /// <summary>Every section id in sidebar order.</summary>
    internal static ImmutableArray<string> Order { get; } = Flatten( Arrange( Available( ) ) );

    /// <summary>The pages already built and the current section's page, with embedded sections mapped to their owner.</summary>
    internal static HashSet<string> PagesToRebuild( IEnumerable<string> builtPageKeys, string currentSection )
    {
        return builtPageKeys
            .Append( currentSection )
            .Select( PageOf )
            .ToHashSet( StringComparer.Ordinal );
    }

    internal static string PageOf( string section )
    {
        foreach ( var (page, children) in Embedded )
        {
            if ( children.Contains( section ) )
            {
                return page;
            }
        }

        return section;
    }

    internal static IEnumerable<string> OnPage( string page ) => new[] { page }.Concat( Embedded.GetValueOrDefault( page, [] ) );

    internal static IEnumerable<string> EmbeddedIn( string page ) => Embedded.GetValueOrDefault( page, [] );

    internal static int ModifiedOnPage( ConfigSnapshot snapshot, string page ) =>
        OnPage( page )
            .Sum( section => SettingsDefaults.Count( snapshot, section ) );

    internal static AppConfig ResetPage( AppConfig config, string page )
    {
        foreach ( var section in OnPage( page ) )
        {
            config = SettingsDefaults.Reset( config, section );
        }

        return config;
    }

    /// <summary>The groups for the sections that exist, each in its listed order; sections no group names come last.</summary>
    internal static ImmutableArray<Group> Arrange( IReadOnlyList<string> available )
    {
        var builder = ImmutableArray.CreateBuilder<Group>( );
        foreach ( var group in Groups )
        {
            var present = group
                .Sections.Where( available.Contains )
                .ToImmutableArray( );

            if ( !present.IsEmpty )
            {
                builder.Add( group with { Sections = present } );
            }
        }

        var named = Groups.SelectMany( group => group.Sections );
        var others = available
            .Except( named )
            .ToImmutableArray( );

        if ( !others.IsEmpty )
        {
            builder.Add( new Group( SettingsGroupIds.More, others ) );
        }

        return builder.ToImmutable( );
    }

    /// <summary>Every section id in sidebar order.</summary>
    internal static ImmutableArray<string> Flatten( ImmutableArray<Group> groups ) => [.. groups.SelectMany( group => group.Sections )];
}

file static class LocalNames
{
    internal const string Background = "background";

    internal const string Boards = "boards";

    internal const string Capture = "capture";

    internal const string ClickHighlight = "clickHighlight";

    internal const string Daemon = "daemon";

    internal const string Drawing = "drawing";

    internal const string InputHud = "inputHud";

    internal const string Keybindings = "keybindings";

    internal const string Logging = "logging";

    internal const string Overlay = "overlay";

    internal const string Passthrough = "passthrough";

    internal const string Pdf = "pdf";

    internal const string Performance = "performance";

    internal const string Presets = "presets";

    internal const string Session = "session";

    internal const string Toolbar = "toolbar";

    internal const string Tablet = "tablet";
}
