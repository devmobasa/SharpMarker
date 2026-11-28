using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every top-level palette row for a fixed set of queries, in a fixed scene: its group, what it runs, its caption, whether it is
/// available, and which row has the focus. The rows are read from the palette itself, not from the few it draws. A query that found
/// rows before close matches keeps them exactly; one that found none may show only the Close matches group.
/// </summary>
public sealed partial class PaletteSearchRowsGoldenTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private const string RowsField = "_help";

    private const string ResultsField = "_results";

    private const string FocusField = "_focus";

    private const string PrepareMethod = "PreparePaletteRow";

    private const string RowMethod = "Row";

    private static readonly Regex Guids = new( "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}", RegexOptions.IgnoreCase );

    [Fact]
    public void EveryQueryKeepsItsRowsAndFocus( )
    {
        var text = new StringBuilder( );
        Record( text, Ready( UiText.English, selected: false ), PaletteSearchQueries.All );
        Record( text, Ready( UiText.SimplifiedChinese, selected: false ), PaletteSearchQueries.All );
        Record( text, Ready( UiText.English, selected: true ), PaletteSearchQueries.WithSelection );

        var golden = text.ToString( );
        Assert.DoesNotMatch( Guids, golden );
        GoldenFile.AssertMatches( golden, nameof( PaletteSearchRowsGoldenTests ) );
    }

    private static void Record( StringBuilder text, Scenario s, string[] queries )
    {
        var language = s.App.UiText.Language;
        var selection = s.App.State.Selection.Length;
        s.Command( CommandNames.OpenCommandPalette );
        foreach ( var query in queries )
        {
            s.Key( TestKeys.CtrlU );
            if ( query.Length > 0 )
            {
                s.Text( query );
            }

            text.AppendLine( $"== {language}, {selection} selected, [{query}]" );
            AppendRows( text, s );
        }

        s.Key( TestKeys.Escape );
    }

    private static void AppendRows( StringBuilder text, Scenario s )
    {
        var surface = Palette( s );
        var rows = Field<ImmutableArray<CommandPanelRow>>( surface, RowsField );
        var results = Field<Dictionary<int, PaletteResult>>( surface, ResultsField );
        var focus = Field<int>( surface, FocusField );
        AssertCloseMatchesStandAlone( rows, s.App.UiText.CommandPanel.CloseMatches );
        if ( rows.IsEmpty )
        {
            text.AppendLine( "  (no rows)" );

            return;
        }

        for ( var index = 0; index < rows.Length; index++ )
        {
            var marker = index == focus ? ">" : " ";
            text.AppendLine( $" {marker}{index,3} {Describe( surface, rows[index], results.GetValueOrDefault( index ), index, s.Session )}" );
        }
    }

    /// <summary>Close matches appear only where nothing else was found, so their group is the only one.</summary>
    private static void AssertCloseMatchesStandAlone( ImmutableArray<CommandPanelRow> rows, string heading )
    {
        if ( rows.Any( row => row.Category == heading ) )
        {
            Assert.All( rows, row => Assert.Equal( heading, row.Category ) );
        }
    }

    private static string Describe( CommandPanelSurface surface, CommandPanelRow row, PaletteResult? result, int index, Session session )
    {
        if ( row.Command is null )
        {
            return $"# {row.Category}";
        }

        var visual = Visual( surface, index );
        var available = visual.Enabled ? "available" : "unavailable";
        var identity = result is null ? row.Command.Id.Value : Identity( result, session );

        return $"{row.Category} | {identity} | {visual.Label} | {available} | {visual.Detail}";
    }

    private static string Identity( PaletteResult result, Session session )
    {
        if ( result.More )
        {
            return $"{result.Kind} all ({result.Command})";
        }

        return $"{result.Kind} {result.Command} {Value( result.Value, session )}";
    }

    /// <summary>A result's value as text that stays the same between runs: a page is named by its board and place, not its random id.</summary>
    private static string Value( object? value, Session session )
    {
        if ( value is SceneId page )
        {
            return PagePlace( page, session );
        }

        if ( value is ToolPreset preset )
        {
            return "preset " + preset.Name;
        }

        return value switch
        {
            null => "",
            string name => name,
            IFormattable formattable => formattable.ToString( null, CultureInfo.InvariantCulture ),
            _ => value.ToString( ) ?? ""
        };
    }

    private static string PagePlace( SceneId page, Session session )
    {
        foreach ( var board in session.Document.Boards )
        {
            var place = session.Document
                .PagesOf( board.Id )
                .Select( scene => scene.Id )
                .ToList( )
                .IndexOf( page );

            if ( place >= 0 )
            {
                return $"page {board.Id.Value}/{place + 1}";
            }
        }

        return "page (unknown)";
    }

    private static WidgetVisual Visual( CommandPanelSurface surface, int index )
    {
        Method( PrepareMethod ).Invoke( surface, [index] );

        return ( WidgetVisual ) Method( RowMethod ).Invoke( surface, [index] )!;
    }

    private static CommandPanelSurface Palette( Scenario s ) => s
        .App.State.Surfaces.Items.OfType<CommandPanelSurface>( )
        .Single( surface => surface.Id.Value == TestSurfaceNames.Palette );

    private static T Field<T>( CommandPanelSurface surface, string name )
    {
        var field = typeof( CommandPanelSurface ).GetField( name, Private );
        if ( field is null )
        {
            throw new InvalidOperationException( $"The palette has no field {name}." );
        }

        return ( T ) field.GetValue( surface )!;
    }

    private static MethodInfo Method( string name )
    {
        var method = typeof( CommandPanelSurface ).GetMethod( name, Private, [typeof( int )] );
        if ( method is null )
        {
            throw new InvalidOperationException( $"The palette has no method {name}." );
        }

        return method;
    }
}
