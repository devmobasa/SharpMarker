using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The Keybindings page's header in the Settings window: the notes and the shape-key suggestion share one band under the filters, and
/// the category chips are compact, so the commands start soon below the toolbar.
/// </summary>
public sealed class KeybindingsPageLayoutTests
{
    private const double ToleranceDips = 0.5;

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task TheShapeKeySuggestionKeepsItsOwnWidthBesideTheNotesOrBelowThemInANarrowWindow( bool minimum )
    {
        await SettingsWindowTests.With( ( window, _, _ ) =>
        {
            var button = AboutWindowTests.Find<Button>( window, DragKeybindingNames.Suggest );
            var keys = ConfiguratorText.English.Keybindings;
            var notes = Box( window, Note( window, keys.Drags.ShapeDragHint ) ).Union( Box( window, Note( window, keys.NoKeyHint ) ) );
            var place = Box( window, button );

            Assert.Equal( button.DesiredSize.Width, place.Width, ToleranceDips );
            if ( minimum )
            {
                Assert.True( place.Top >= notes.Bottom, $"The button at {place} is not below the notes at {notes}." );
            }
            else
            {
                Assert.True( place.Left >= notes.Right, $"The button at {place} is not beside the notes at {notes}." );
                Assert.True( place.Top < notes.Bottom, $"The button at {place} is below the notes at {notes}." );
            }

            return Task.CompletedTask;
        }, section: ConfiguratorSections.Keybindings, minimum: minimum );
    }

    [AvaloniaFact]
    public async Task CategoryChipsAreCompact( )
    {
        await SettingsWindowTests.With( ( window, _, _ ) =>
        {
            var chips = window
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Where( button => button.Name?.StartsWith( KeybindingNames.CategoryPrefix, StringComparison.Ordinal ) == true )
                .ToArray( );

            Assert.NotEmpty( chips );
            Assert.All( chips, chip => Assert.Equal( CompanionTheme.Metrics.CompactHeight, chip.Bounds.Height ) );

            return Task.CompletedTask;
        }, section: ConfiguratorSections.Keybindings );
    }

    private static TextBlock Note( Window window, string text ) => window
        .GetVisualDescendants( )
        .OfType<TextBlock>( )
        .Single( block => block.Text == text );

    private static Rect Box( Window window, Control control ) => new( control.TranslatePoint( default, window )!.Value, control.Bounds.Size );
}
