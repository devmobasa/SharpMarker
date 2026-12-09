using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ToolbarLayoutPickerTests
{
    private static readonly string Field = FieldNames.Of( ToolbarLayoutSettings.Section, "layout" );

    [AvaloniaTheory]
    [InlineData( ToolbarLayout.Simple, 0, false )]
    [InlineData( ToolbarLayout.Regular, 1, false )]
    [InlineData( ToolbarLayout.Advanced, 2, false )]
    [InlineData( ToolbarLayout.Advanced, 2, true )]
    public async Task TheLayoutCardsShowTheDraftAndSaveTheChoice( ToolbarLayout layout, int index, bool automation )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var picker = AboutWindowTests.Find<Control>( window, Field );
            picker.BringIntoView( );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            var cards = picker
                .GetVisualDescendants( )
                .OfType<RadioButton>( )
                .ToArray( );
            Assert.Equal( new[] { "Simple", "Regular", "Advanced" }, cards.Select( AutomationProperties.GetName ) );
            Assert.Equal( document.Config.Toolbar.Layout.ToString( ), AutomationProperties.GetName( Assert.Single( cards, card => card.IsChecked == true ) ) );
            Assert.All( cards, card => Assert.NotNull( Assert.Single( card.GetVisualDescendants( ).OfType<StylePreviewImage>( ) ).Source ) );

            if ( automation )
            {
                new RadioButtonAutomationPeer( cards[index] ).Select( );
            }
            else
            {
                Assert.True( cards[index].Focus( NavigationMethod.Tab ) );
                window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
                window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            }

            Assert.Equal( layout, document.Config.Toolbar.Layout );
            Assert.True( await document.SaveAsync( ) );

            var saved = new ConfigurationDocument( new( paths ) );
            await saved.LoadAsync( );

            Assert.Equal( layout, saved.Config.Toolbar.Layout );
            Assert.True( cards[index].IsChecked );
        }, section: ToolbarLayoutSettings.Section );
    }

    internal static void Choose( EditorWindow window, ToolbarLayout layout ) =>
        AboutWindowTests.SelectRadio( window, Field + "_" + layout );

    [AvaloniaFact]
    public async Task SearchShowsTheLayoutBreadcrumbAndSpotlightsTheCards( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            SettingsSearchWindowTests.Search( window, "layout" );
            var result = AboutWindowTests.Find<Button>( window, SearchResultsView.ResultName( SearchKind.Setting, ToolbarLayoutSettings.Section, "layout" ) );
            var captions = result
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .Select( block => string.Concat( block.Inlines!.OfType<Run>( ).Select( run => run.Text ) ) );

            Assert.Contains( "Toolbar › Appearance", captions );
            AboutWindowTests.Click( result );
            window.UpdateLayout( );

            var picker = AboutWindowTests.Find<Control>( window, Field );
            Assert.True( picker.IsKeyboardFocusWithin );
            Assert.True( RowSpotlight.IsShown( picker ) );
            await Task.CompletedTask;
        } );
    }
}
