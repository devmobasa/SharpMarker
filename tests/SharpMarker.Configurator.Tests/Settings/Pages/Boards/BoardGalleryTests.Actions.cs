using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class BoardGalleryTests
{
    [AvaloniaTheory]
    [InlineData( " copy" )]
    [InlineData( " 副本" )]
    public async Task TemplateCopyReservesTheLocalizedSuffixWithoutSplittingEmoji( string suffix )
    {
        var stem = new string( 'b', 64 - suffix.Length - 1 );
        var notes = Seed.Boards.Templates[1] with { Name = $"{stem}😀" };
        var boards = Seed.Boards with { Templates = Seed.Boards.Templates.SetItem( 1, notes ) };

        await PresetsTestHost.Run( host =>
        {
            if ( suffix == " 副本" )
            {
                host.Window.ApplyLanguage( ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese,
                    new( UiLanguageNames.SimplifiedChinese, UiLanguageNames.SimplifiedChinese ) ) );
            }

            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Duplicate );

            var copy = host.Document.Config.Boards.Templates[^1];
            Assert.Equal( "notes-copy", copy.Id );
            Assert.Equal( $"{stem}{suffix}", copy.Name );

            return Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed with { Boards = boards } );
    }

    [AvaloniaFact]
    public async Task AnExplicitDesktopOverrideCanResetButNeverOffersDeleteOrAddsADefaultDesktopCard( )
    {
        var config = new AppConfig { Boards = new( ) { Templates = [new( ) { Id = "overlay", Name = "Desktop", Pinned = true }] } };
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Select( host.Window, "overlay" );
            var card = host.Find<Border>( BoardsNames.GalleryPart( "overlay", BoardsNames.Card ) );
            Assert.Contains( card.GetVisualDescendants( ).OfType<TextBlock>( ), text => text.Text == "Customized" );
            var menu = BoardGalleryTestActions.Menu( host.Window, "overlay" );
            Assert.DoesNotContain( menu.Items.OfType<MenuItem>( ), item => Equals( item.Header, "Delete…" ) );
            menu.Hide( );
            BoardGalleryTestActions.Invoke( host.Window, "overlay", BoardsNames.Reset );
            Assert.Empty( host.Document.Config.Boards.Templates );
            Assert.False( host.Exists( BoardsNames.GalleryPart( "overlay", BoardsNames.Card ) ) );
            host.Click( BoardsNames.Undo );
            Assert.True( Assert.Single( host.Document.Config.Boards.Templates ).Pinned );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: config );
    }

    [AvaloniaFact]
    public async Task ChangingAnIdKeepsTheSelectedTemplateAndItsMenuAndStartBoardTogether( )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Select( host.Window, "notes" );
            host.Type( BoardsNames.Template( 1, BoardsNames.Id ), "ideas" );
            Assert.Equal( "ideas", host.Document.Config.Boards.Start );
            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "ideas", BoardsNames.Card ) ).BorderBrush );
            BoardGalleryTestActions.Invoke( host.Window, "ideas", BoardsNames.Edit );
            Assert.Equal( BoardsNames.Template( 1, BoardsNames.Name ), Focused( host )?.Name );
            BoardGalleryTestActions.Delete( host.Window, "ideas" );
            host.Click( BoardsNames.Undo );
            Assert.Contains( host.Document.Config.Boards.Templates, template => template.Id == "ideas" );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task TheMenuOpensFromTheKeyboardAndEnterActivatesDuplicate( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var button = host.Find<Button>( BoardsNames.GalleryPart( "notes", BoardsNames.Menu ) );
            Assert.True( button.Focus( NavigationMethod.Tab ) );
            host.Window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            var menu = Assert.IsType<MenuFlyout>( Avalonia.Controls.Primitives.FlyoutBase.GetAttachedFlyout( button ) );
            Assert.True( menu.IsOpen );
            var duplicate = menu.Items.OfType<MenuItem>( ).Single( item => Equals( item.Header, "Duplicate" ) );
            Assert.True( duplicate.Focus( NavigationMethod.Directional ) );
            duplicate.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter } );
            Assert.Contains( host.Document.Config.Boards.Templates, template => template.Id == "notes-copy" );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task DuplicateFindsFreeNamesAndIdsInsertsAfterSourceAndFocusesItsSpotlitCopy( )
    {
        await PresetsTestHost.Run( async host =>
        {
            ManualSpotlightClock.Attach( host.Window );
            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Duplicate );
            Assert.Equal( ["whiteboard", "notes", "notes-copy"], host.Document.Config.Boards.Templates.Select( template => template.Id ) );
            var copy = host.Document.Config.Boards.Templates[^1];
            Assert.Equal( Seed.Boards.Templates[^1] with { Id = "notes-copy", Name = "Notes copy" }, copy );
            Assert.True( RowSpotlight.IsShown( host.Find<Border>( BoardsNames.GalleryPart( "notes-copy", BoardsNames.Card ) ) ) );
            var name = host.Find<TextBox>( BoardsNames.Template( 2, BoardsNames.Name ) );
            Assert.Same( name, Focused( host ) );
            Assert.Equal( "Notes copy", name.SelectedText );

            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Duplicate );
            Assert.Equal( ["whiteboard", "notes", "notes-copy-2", "notes-copy"], host.Document.Config.Boards.Templates.Select( template => template.Id ) );
            Assert.Equal( "Notes copy 2", host.Document.Config.Boards.Templates[2].Name );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task StartBoardActionSetsTheChoiceAndChipAndThenLeavesTheMenu( )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Invoke( host.Window, "blueprint", BoardsNames.UseStart );
            Assert.Equal( "blueprint", host.Document.Config.Boards.Start );
            Assert.True( host.Find<Border>( BoardsNames.GalleryPart( "blueprint", BoardsNames.StartChip ) ).IsVisible );
            Assert.False( host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.StartChip ) ).IsVisible );
            var menu = BoardGalleryTestActions.Menu( host.Window, "blueprint" );
            Assert.DoesNotContain( menu.Items.OfType<MenuItem>( ), item => Equals( item.Header, "Use as start board" ) );
            Assert.DoesNotContain( menu.Items.OfType<MenuItem>( ), item => Equals( item.Header, "Delete…" ) );
            menu.Hide( );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaTheory]
    [InlineData( "cancel" )]
    [InlineData( "escape" )]
    [InlineData( "edit" )]
    public async Task DeleteAsksInPlaceAndCancelEscapeOrAnotherEditWithdrawsIt( string withdrawal )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Remove );
            var card = host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.Card ) );
            var question = host.Find<TextBlock>( BoardsNames.GalleryPart( "notes", BoardsNames.Remove ) + ConfirmAction.QuestionSuffix );
            Assert.True( question.IsEffectivelyVisible );
            Assert.Contains( question, card.GetVisualDescendants( ).OfType<TextBlock>( ) );
            Assert.Equal( "Delete “Notes”? New boards stop offering it. Boards already made from it keep their look.", question.Text );
            Assert.False( host.Find<Button>( BoardsNames.GalleryPart( "notes", BoardsNames.Select ) ).IsEffectivelyVisible );
            switch ( withdrawal )
            {
                case "cancel":
                    host.Click( BoardsNames.GalleryPart( "notes", BoardsNames.Remove ) + ConfirmAction.CancelSuffix );

                    break;
                case "escape":
                    host.Window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );

                    break;
                case "edit":
                    host.Find<NumericUpDown>( FieldNames.Of( ConfiguratorSections.Boards, "maxCount" ) ).Value = 30;

                    break;
            }

            Assert.False( question.IsEffectivelyVisible );
            Assert.Equal( BoardsNames.GalleryPart( "notes", BoardsNames.Select ), Focused( host )?.Name );
            Assert.True( host.Find<Button>( BoardsNames.GalleryPart( "notes", BoardsNames.Select ) ).IsEffectivelyVisible );
            Assert.Equal( Seed.Boards.Templates, host.Document.Config.Boards.Templates );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task DeleteKeepsAnUnknownStartAsBeforeAndUndoRestoresTheCardInPlace( )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Select( host.Window, "notes" );
            BoardGalleryTestActions.Delete( host.Window, "notes" );
            Assert.Single( host.Document.Config.Boards.Templates );
            Assert.Equal( "notes", host.Document.Config.Boards.Start );
            var gallery = host.Find<BoardGalleryGrid>( BoardsNames.Gallery );
            Assert.Same( host.Find<Border>( BoardsNames.Removed ), gallery.Children[^1] );
            host.Click( BoardsNames.Undo );
            Assert.Equal( Seed.Boards.Templates, host.Document.Config.Boards.Templates );
            Assert.Equal( "Notes", host.Find<TextBox>( BoardsNames.Template( 2, BoardsNames.Name ) ).Text );
            Assert.Equal( BoardsNames.Template( 2, BoardsNames.Name ), Focused( host )?.Name );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task SearchRevealsAShippedBoardAndRightClickOpensItsRealMenu( )
    {
        await PresetsTestHost.Run( async host =>
        {
            ManualSpotlightClock.Attach( host.Window );
            host.Type( EditorNames.SettingsSearch, "Graph paper" );
            host.Window.UpdateLayout( );
            host.Click( SearchResultsView.ResultName( SearchKind.Template, ConfiguratorSections.Boards, "graph-paper" ) );
            var card = host.Find<Border>( BoardsNames.GalleryPart( "graph-paper", BoardsNames.Card ) );
            Assert.True( RowSpotlight.IsShown( card ) );
            Assert.Same( CompanionTheme.Brushes.Accent, card.BorderBrush );
            card.RaiseEvent( new ContextRequestedEventArgs( ) { RoutedEvent = Control.ContextRequestedEvent } );
            var target = host.Find<Button>( BoardsNames.GalleryPart( "graph-paper", BoardsNames.Menu ) );
            var menu = Assert.IsType<MenuFlyout>( Avalonia.Controls.Primitives.FlyoutBase.GetAttachedFlyout( target ) );
            Assert.True( menu.IsOpen );
            menu.Hide( );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task DiscardAndLanguageSwitchKeepASelectionThatStillExistsAndDropARemovedOne( )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Select( host.Window, "notes" );
            host.Type( BoardsNames.Template( 1, BoardsNames.Name ), "Renamed" );
            host.Click( EditorNames.Discard );
            await PresetsTestHost.UntilAsync( ( ) => host.Find<TextBox>( BoardsNames.Template( 1, BoardsNames.Name ) ).Text == "Notes" );
            await Settle( host );
            Assert.Equal( "Notes", host.Find<TextBox>( BoardsNames.Template( 1, BoardsNames.Name ) ).Text );
            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.Card ) ).BorderBrush );
            host.Window.ApplyLanguage( ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese,
                new( UiLanguageNames.SimplifiedChinese, UiLanguageNames.SimplifiedChinese ) ) );

            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.Card ) ).BorderBrush );
            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Duplicate );
            host.Click( EditorNames.Discard );
            await PresetsTestHost.UntilAsync( ( ) => !host.Exists( BoardsNames.GalleryPart( "notes-copy", BoardsNames.Card ) ) );
            await Settle( host );
            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "whiteboard", BoardsNames.Card ) ).BorderBrush );
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }
}
