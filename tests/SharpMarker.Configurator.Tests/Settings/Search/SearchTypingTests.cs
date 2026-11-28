using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Typing in the search box searches the index built once, and updates the results in place: a result the next keystroke still finds
/// keeps its row and button, with the new words emphasised, and one it no longer finds goes.
/// </summary>
public sealed class SearchTypingTests
{
    private const string Thickness = "defaultThickness";

    [AvaloniaFact]
    public async Task TypingKeepsTheIndexAndTheRowsOfTheResultsStillFound( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var box = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            var name = SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, Thickness );
            SettingsWindowTests.Type( box, "thick" );
            var index = window.SearchIndex;
            var row = AboutWindowTests.Find<Button>( window, name );

            SettingsWindowTests.Type( box, "thickn" );

            Assert.True( index == window.SearchIndex );
            Assert.Same( row, AboutWindowTests.Find<Button>( window, name ) );
            Assert.Contains( "thickn", EmphasisedRuns( row ) );

            SettingsWindowTests.Type( box, "thick pdf" );

            Assert.DoesNotContain( window.GetLogicalDescendants( ).OfType<Button>( ), button => button.Name == name );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The emphasised runs of a result's texts, which follow the words of the current query.</summary>
    private static IEnumerable<string?> EmphasisedRuns( Button row ) => row
        .GetVisualDescendants( )
        .OfType<TextBlock>( )
        .SelectMany( block => block.Inlines ?? [] )
        .OfType<Run>( )
        .Where( run => run.FontWeight == CompanionTheme.Type.BodyStrong.Weight )
        .Select( run => run.Text );
}
