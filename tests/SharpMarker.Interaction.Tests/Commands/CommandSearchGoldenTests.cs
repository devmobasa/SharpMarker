using System.Text;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The commands the palette's search finds for each recorded query, in order, in both languages, with a fixed toggle state and with
/// none. Close matches are found only where this search finds nothing, so this record never changes with them.
/// </summary>
public sealed class CommandSearchGoldenTests
{
    [Fact]
    public void SearchFindsTheSameCommandsInTheSameOrder( )
    {
        var text = new StringBuilder( );
        Record( text, UiText.English );
        Record( text, UiText.SimplifiedChinese );

        GoldenFile.AssertMatches( text.ToString( ), nameof( CommandSearchGoldenTests ) );
    }

    private static void Record( StringBuilder text, UiText language )
    {
        var catalog = Scenario
            .Start( uiText: language )
            .App.Commands;

        foreach ( var query in PaletteSearchQueries.All )
        {
            text.AppendLine( $"{language.Language} [{query}] without a reader: {Ids( catalog.Search( query ) )}" );
            text.AppendLine( $"{language.Language} [{query}] with a reader: {Ids( catalog.Search( query, IsOn ) )}" );
        }
    }

    /// <summary>A fixed state: the status bar and the toolbar show, every other toggle is off.</summary>
    private static bool IsOn( string command ) => command is CommandNames.ToggleStatusBar or CommandNames.ToggleToolbar;

    private static string Ids( IReadOnlyList<CommandDef> commands )
    {
        if ( commands.Count == 0 )
        {
            return "(none)";
        }

        return string.Join( ' ', commands.Select( command => command.Id.Value ) );
    }
}
