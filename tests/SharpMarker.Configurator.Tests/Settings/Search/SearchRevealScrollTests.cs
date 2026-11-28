using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// A reveal leaves its row in view wherever the row sits on a long page. A reveal scrolls and then focuses a control in the row,
/// and the focus must not scroll the page again: measured before the page is laid out at its new offset, it would count the
/// offset twice and scroll past the row, as far as the end of the page.
/// </summary>
public sealed class SearchRevealScrollTests
{
    private const int TemplateCount = 24;

    private const int DeepTemplate = 20;

    [AvaloniaTheory]
    [InlineData( CommandIds.ToolPen )]
    [InlineData( CommandIds.EditUndo )]
    [InlineData( CommandIds.ZoomResetZoom )]
    public async Task AKeybindingResultLeavesItsRowInViewAndFocused( string command )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var box = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            box.Focus( );
            SettingsWindowTests.Type( box, command );
            window.UpdateLayout( );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Command, ConfiguratorSections.Keybindings, command ) ) );
            await AboutWindowTests.Settle( );

            var row = AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, command ) );
            AssertInView( row );
            Assert.True( row.IsKeyboardFocusWithin );
        } );
    }

    [AvaloniaFact]
    public async Task RevealOnTheKeybindingsPageLeavesAnEarlierRowInView( )
    {
        await KeybindingsPageTests.Run( async host =>
        {
            host.Page.Reveal( new CommandId( CommandIds.EditUndo ) );
            await AboutWindowTests.Settle( );

            var row = host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, new CommandId( CommandIds.EditUndo ) ) );
            AssertInView( row );
            Assert.True( row.IsKeyboardFocusWithin );
        } );
    }

    [AvaloniaFact]
    public async Task ABoardTemplateFarDownTheBoardsPageIsRevealedInView( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            ImmutableArray<BoardTemplateConfig> templates =
            [
                .. Enumerable
                    .Range( 1, TemplateCount )
                    .Select( index => new BoardTemplateConfig { Id = $"b{index:00}", Name = $"Board {index:00}", Color = "#203040", Paper = "grid" } )
            ];

            document.Update( config => config with { Boards = config.Boards with { Templates = templates } } );
            window.Rebuild( );
            var box = AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );
            box.Focus( );
            SettingsWindowTests.Type( box, $"Board {DeepTemplate}" );
            window.UpdateLayout( );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, $"search_result_boards_template_b{DeepTemplate}" ) );
            window.UpdateLayout( );

            var card = AboutWindowTests.Find<Border>( window, BoardsNames.GalleryPart( $"b{DeepTemplate}", BoardsNames.Card ) );
            Assert.True( card.IsKeyboardFocusWithin );
            AssertInView( card );
            Assert.Equal( $"Board {DeepTemplate}", AboutWindowTests.Find<TextBox>( window, $"template_{DeepTemplate - 1}_name" ).Text );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Asserts that <paramref name="control"/> lies wholly inside the viewport of the page that scrolls it.</summary>
    private static void AssertInView( Control control )
    {
        var scroll = control
            .GetVisualAncestors( )
            .OfType<ScrollViewer>( )
            .First( );

        scroll.UpdateLayout( );
        var top = control.TranslatePoint( new Point( 0, 0 ), scroll );
        Assert.NotNull( top );
        Assert.InRange( top.Value.Y, 0, scroll.Viewport.Height - control.Bounds.Height );
    }
}
