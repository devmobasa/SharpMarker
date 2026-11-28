using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Removing a board template leaves an Undo notice in its place, which lasts until the next removal, an edit or leaving the page.</summary>
public sealed class BoardRemovalUndoTests
{
    private static readonly BoardsConfig Boards = new( )
    {
        Start = "kanban",
        Templates =
        [
            new( ) { Id = "sprint", Name = "Sprint", Color = "#102030", Paper = "grid" },
            new( ) { Id = "kanban", Name = "Kanban", Color = "#203040", Paper = "lines" },
            new( ) { Id = "retro", Name = "Retro", Color = "#304050", Paper = "plain" }
        ]
    };

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    /// <summary>The notice, while it is on the page; none otherwise.</summary>
    private static Border? Notice( Window window ) => window
        .GetVisualDescendants( )
        .OfType<Border>( )
        .FirstOrDefault( border => border.Name == BoardsNames.Removed );

    private static void Show( Window window, ConfigurationDocument document )
    {
        document.Update( config => config with { Boards = Boards } );
        (( EditorWindow ) window).Rebuild( );
        EditorTests.SelectSection( window, ConfiguratorSections.Boards );
    }

    private static string[] Ids( ConfigurationDocument document ) => [.. document.Config.Boards.Templates.Select( template => template.Id )];

    [AvaloniaFact]
    public async Task RemovingATemplateNamesItInAnInlineNoticeWithUndo( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            Assert.Null( Notice( window ) );

            BoardGalleryTestActions.Delete( window, "kanban" );
            window.UpdateLayout( );

            Assert.Equal( ["sprint", "retro"], Ids( document ) );
            Assert.True( Notice( window )!.IsEffectivelyVisible );
            var text = window
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .Single( block => block.Text == "Removed “Kanban”." );

            Assert.Equal( AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting( text ) );
            Assert.Equal( "Undo removing Kanban", AutomationProperties.GetName( Find<Button>( window, BoardsNames.Undo ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheNoticeTakesTheRemovedCardsPlaceAndUndoPutsTheTemplateAndItsCardBack( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            var cards = Find<BoardGalleryGrid>( window, BoardsNames.Gallery );

            BoardGalleryTestActions.Delete( window, "kanban" );
            Assert.Equal( 7, cards.Children.Count );
            Assert.Same( Notice( window ), cards.Children[5] );

            AboutWindowTests.Click( Find<Button>( window, BoardsNames.Undo ) );
            window.UpdateLayout( );

            Assert.Equal( ["sprint", "kanban", "retro"], Ids( document ) );
            Assert.Equal( 7, cards.Children.Count );
            Assert.All( cards.Children, child => Assert.IsNotType<Button>( child ) );
            Assert.Equal( "kanban", document.Config.Boards.Start );
            Assert.Null( Notice( window ) );

            // A card is numbered when it is made, so the restored one is the fourth.
            Assert.Equal( "Kanban", Find<TextBox>( window, BoardsNames.Template( 3, BoardsNames.Name ) ).Text );

            BoardGalleryTestActions.Select( window, "retro" );
            SettingsWindowTests.Type( Find<TextBox>( window, BoardsNames.Template( 2, BoardsNames.Name ) ), "Retro 2" );
            Assert.Equal( ["Sprint", "Kanban", "Retro 2"], document.Config.Boards.Templates.Select( template => template.Name ) );
            Assert.Equal( "Retro 2", Find<TextBox>( window, BoardsNames.Template( 2, BoardsNames.Name ) ).Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task UndoRestoresTheFirstAndLastTemplatesToo( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );

            BoardGalleryTestActions.Delete( window, "sprint" );
            AboutWindowTests.Click( Find<Button>( window, BoardsNames.Undo ) );
            Assert.Equal( ["sprint", "kanban", "retro"], Ids( document ) );

            BoardGalleryTestActions.Delete( window, "retro" );
            AboutWindowTests.Click( Find<Button>( window, BoardsNames.Undo ) );
            Assert.Equal( ["sprint", "kanban", "retro"], Ids( document ) );
            Assert.Equal( "#304050", document.Config.Boards.Templates[2].Color );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheNoticeStaysUntilTheNextRemovalReplacesIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );

            BoardGalleryTestActions.Delete( window, "sprint" );
            BoardGalleryTestActions.Delete( window, "kanban" );
            window.UpdateLayout( );

            Assert.Equal( ["retro"], Ids( document ) );
            Assert.Single( window
                .GetVisualDescendants( )
                .OfType<TextBlock>( ), block => block.Text == "Removed “Kanban”." );

            AboutWindowTests.Click( Find<Button>( window, BoardsNames.Undo ) );
            Assert.Equal( ["kanban", "retro"], Ids( document ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AnEditElsewhereOrLeavingThePageTakesTheNoticeAway( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            BoardGalleryTestActions.Delete( window, "kanban" );
            Assert.NotNull( Notice( window ) );

            Find<NumericUpDown>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ).Value = 30;
            SettingsWindowTests.EndFrame( );
            Assert.Null( Notice( window ) );

            BoardGalleryTestActions.Delete( window, "retro" );
            Assert.NotNull( Notice( window ) );

            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            Assert.Null( Notice( window ) );
            Assert.Equal( ["sprint"], Ids( document ) );
            await Task.CompletedTask;
        } );
    }
}
