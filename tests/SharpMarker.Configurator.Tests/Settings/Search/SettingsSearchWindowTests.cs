using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The sidebar search: Ctrl+F, the results view, its keyboard use, opening a result, and the launch argument.</summary>
public sealed class SettingsSearchWindowTests
{
    internal static TextBox Box( Window window ) => AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch );

    internal static void Press( Window window, Key key, PhysicalKey physical, RawInputModifiers modifiers = RawInputModifiers.None ) =>
        window.KeyPress( key, modifiers, physical, null );

    internal static string? Focused( Window window ) => (window.FocusManager!.GetFocusedElement( ) as Control)?.Name;

    internal static string PageTitle( Window window ) => AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text!;

    internal static bool ResultsShown( Window window ) => window
        .GetVisualDescendants( )
        .OfType<StackPanel>( )
        .Any( panel => panel is { Name: SearchResultsView.ViewName, IsEffectivelyVisible: true } );

    private static Border RowOf( Control control ) => control
        .GetVisualAncestors( )
        .OfType<Border>( )
        .First( );

    internal static void Search( Window window, string text )
    {
        Box( window ).Focus( );
        SettingsWindowTests.Type( Box( window ), text );
        window.UpdateLayout( );
    }

    [AvaloniaFact]
    public async Task CtrlFFocusesTheSearchBoxAndTypingShowsResultsGroupedBySectionWithCounts( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Press( window, Key.F, PhysicalKey.F, RawInputModifiers.Control );
            Assert.Equal( EditorNames.SettingsSearch, Focused( window ) );
            Assert.False( ResultsShown( window ) );

            Search( window, "thickness" );

            Assert.True( ResultsShown( window ) );
            Assert.Equal( "Search results", PageTitle( window ) );
            var expected = SettingsSearch.Find( document.Config, "thickness", text: ConfiguratorText.English );
            Assert.True( expected.Length > 1 );
            foreach ( var group in expected )
            {
                var heading = AboutWindowTests.Find<TextBlock>( window, SearchResultsView.GroupPrefix + group.Section );
                Assert.Equal( group.Title + " · " + group.Results.Length, heading.Text );
            }

            Assert.Equal( expected.Sum( group => group.Results.Length ), window
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Count( button => button.Name?.StartsWith( SearchResultsView.ResultPrefix, StringComparison.Ordinal ) == true ) );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task MatchedWordsAreStrongInTheAccentColour( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, "THICK" );

            var button = AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, "defaultThickness" ) );

            var runs = button
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .SelectMany( block => block.Inlines!.OfType<Run>( ) )
                .ToArray( );

            var emphasised = runs
                .Where( run => run.FontWeight == CompanionTheme.Type.BodyStrong.Weight )
                .ToArray( );

            Assert.Contains( emphasised, run => run.Text == "thick" || run.Text == "Thick" );
            Assert.All( emphasised, run => Assert.Equal( CompanionTheme.Brushes.TextAccent, run.Foreground ) );
            Assert.Contains( runs, run => run.FontWeight != CompanionTheme.Type.BodyStrong.Weight );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EnterInTheBoxOpensTheFirstResultKeepsTheQueryAndScrollsFocusesAndSpotlightsItsRow( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Press( window, Key.F, PhysicalKey.F, RawInputModifiers.Control );
            Search( window, "tour on first run" );

            Press( window, Key.Enter, PhysicalKey.Enter );
            window.UpdateLayout( );

            Assert.False( ResultsShown( window ) );
            Assert.Equal( "tour on first run", Box( window ).Text );
            Assert.Equal( "Overlay", PageTitle( window ) );
            Assert.Equal( FieldNames.Of( ConfiguratorSections.Overlay, "onboardingHints" ), Focused( window ) );
            Assert.True( RowSpotlight.IsShown( RowOf( AboutWindowTests.Find<CheckBox>( window,
                FieldNames.Of( ConfiguratorSections.Overlay, "onboardingHints" ) ) ) ) );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task OpeningAResultInALongPageScrollsItsRowIntoView( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            window.Height = 440;
            Search( window, "update check interval" );
            Press( window, Key.Enter, PhysicalKey.Enter );
            window.UpdateLayout( );

            var field = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( "daemon", "updateCheckHours" ) );
            var scroller = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
            var top = field.TranslatePoint( default, scroller )!.Value.Y;

            Assert.Equal( "Daemon", PageTitle( window ) );
            Assert.InRange( top, 0, scroller.Bounds.Height );
            Assert.True( field.IsKeyboardFocusWithin );
            Assert.True( RowSpotlight.IsShown( RowOf( field ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task DownEntersTheResultsArrowsMoveAndUpFromTheFirstReturnsToTheBox( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Box( window ).Focus( );
            Search( window, "thickness" );

            Press( window, Key.Down, PhysicalKey.ArrowDown );
            var names = window
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Where( button => button.Name?.StartsWith( SearchResultsView.ResultPrefix, StringComparison.Ordinal ) == true )
                .Select( button => button.Name )
                .ToArray( );

            Assert.Equal( names[0], Focused( window ) );
            Press( window, Key.Down, PhysicalKey.ArrowDown );
            Assert.Equal( names[1], Focused( window ) );
            Press( window, Key.Up, PhysicalKey.ArrowUp );
            Assert.Equal( names[0], Focused( window ) );

            Press( window, Key.Up, PhysicalKey.ArrowUp );
            Assert.Equal( EditorNames.SettingsSearch, Focused( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ActivatingAResultOpensItsSection( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, "idle" );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Setting, ToolbarLayoutSettings.Section, "idleFade" ) ) );

            window.UpdateLayout( );

            Assert.Equal( "Toolbar", PageTitle( window ) );
            Assert.Equal( FieldNames.Of( ToolbarLayoutSettings.Section, "idleFade" ), Focused( window ) );
            Assert.Equal( "toolbar", (( ListBoxItem ) EditorTests.Sections( window ).SelectedItem!).Tag );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EscapeInTheBoxClearsItAndShowsTheSectionAgain( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Box( window ).Focus( );
            Search( window, "thickness" );

            Press( window, Key.Escape, PhysicalKey.Escape );
            window.UpdateLayout( );

            Assert.Equal( "", Box( window ).Text );
            Assert.False( ResultsShown( window ) );
            Assert.Equal( "Interface", PageTitle( window ) );
            Assert.Equal( EditorNames.SettingsSearch, Focused( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task NoResultsSaysSoAndSuggestsCheckingTheSpelling( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, "zzzq" );

            Assert.Equal( "No settings match “zzzq”.", AboutWindowTests.Find<TextBlock>( window, SearchResultsView.EmptyName ).Text );
            Assert.Contains( "spelling", AboutWindowTests.Find<TextBlock>( window, SearchResultsView.HintName ).Text, StringComparison.Ordinal );
            Assert.DoesNotContain( window
                .GetVisualDescendants( )
                .OfType<Button>( ), button => button.Name?.StartsWith( SearchResultsView.ResultPrefix, StringComparison.Ordinal ) == true );

            Press( window, Key.Enter, PhysicalKey.Enter );
            Assert.True( ResultsShown( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AKeybindingResultOpensKeybindingsClearsItsSearchAndFocusesTheEditor( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, KeybindingNames.Search ), "zzzz" );
            Search( window, CommandIds.ToolPen );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Command, ConfiguratorSections.Keybindings, CommandIds.ToolPen ) ) );

            await AboutWindowTests.Settle( );

            var row = AboutWindowTests.Find<Border>( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) );
            var focused = TopLevel.GetTopLevel( window )!.FocusManager!.GetFocusedElement( ) as Visual;
            Assert.Equal( "Keybindings", PageTitle( window ) );
            Assert.Equal( "", AboutWindowTests.Find<TextBox>( window, KeybindingNames.Search ).Text );
            Assert.True( row.IsEffectivelyVisible );
            Assert.True( row.IsVisualAncestorOf( focused ) );
            Assert.True( RowSpotlight.IsShown( row ) );
        } );
    }

    [AvaloniaFact]
    public async Task ABoardTemplateAndTheBoardsSettingsAreFoundAndOpened( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            BoardTemplateConfig template = new( ) { Id = "kanban", Name = "Team Kanban", Color = "#203040", Paper = "grid" };
            document.Update( config => config with { Boards = config.Boards with { Templates = [template] } } );
            window.Rebuild( );
            Search( window, "team kanban" );

            Press( window, Key.Enter, PhysicalKey.Enter );
            window.UpdateLayout( );

            Assert.Equal( "Boards", PageTitle( window ) );
            Assert.Equal( BoardsNames.GalleryPart( "kanban", BoardsNames.Select ), Focused( window ) );

            Search( window, "most boards" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Setting, ConfiguratorSections.Boards, BoardKeys.MaxCount ) ) );

            window.UpdateLayout( );

            Assert.True( AboutWindowTests.Find<NumericUpDown>( window,
                FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ).IsKeyboardFocusWithin );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheResultsFollowARebuildOfTheWindow( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, "thickness" );

            window.Rebuild( );
            window.UpdateLayout( );

            Assert.True( ResultsShown( window ) );
            Assert.Equal( "thickness", Box( window ).Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task CtrlSSavesOnlyWhenThereAreUnsavedChanges( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Press( window, Key.S, PhysicalKey.S, RawInputModifiers.Control );
            await AboutWindowTests.Settle( );
            Assert.False( document.Dirty );

            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 9 } } );
            window.Rebuild( );
            Assert.True( document.Dirty );

            Press( window, Key.S, PhysicalKey.S, RawInputModifiers.Control );
            await AboutWindowTests.Settle( );
            for ( var attempt = 0; attempt < 200 && document.Dirty; attempt++ )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.False( document.Dirty );
            Assert.Equal( 9, document.Config.Drawing.DefaultThickness );
        } );
    }

    [AvaloniaFact]
    public async Task TheWindowOpensWithTheSearchBoxFocusedSoTypingSearches( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            await AboutWindowTests.Settle( );
            Assert.Equal( EditorNames.SettingsSearch, Focused( window ) );

            window.KeyTextInput( "undo" );
            window.UpdateLayout( );

            Assert.Equal( "undo", Box( window ).Text );
            Assert.True( ResultsShown( window ) );
        } );
    }

    [AvaloniaFact]
    public async Task ARebuildAfterOpeningLeavesTheFocusWhereItIs( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            await AboutWindowTests.Settle( );
            var item = ( ListBoxItem ) EditorTests.Sections( window ).SelectedItem!;
            item.Focus( );
            Assert.True( item.IsFocused );

            window.Rebuild( );
            window.IsEnabled = false;
            window.IsEnabled = true;
            await AboutWindowTests.Settle( );

            Assert.NotEqual( EditorNames.SettingsSearch, Focused( window ) );
        } );
    }

    [AvaloniaFact]
    public async Task TheSearchArgumentFillsTheBoxAndShowsTheResultsOverTheLaunchSection( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            await AboutWindowTests.Settle( );
            Assert.Equal( EditorNames.SettingsSearch, Focused( window ) );
            Assert.Equal( "thickness".Length, Box( window ).CaretIndex );
            Assert.Equal( "thickness", Box( window ).Text );
            Assert.True( ResultsShown( window ) );
            Assert.Equal( "boards", (( ListBoxItem ) EditorTests.Sections( window ).SelectedItem!).Tag );

            Press( window, Key.Escape, PhysicalKey.Escape );
            Box( window ).Focus( );
            Press( window, Key.Escape, PhysicalKey.Escape );
            window.UpdateLayout( );

            Assert.False( ResultsShown( window ) );
            Assert.Equal( "Boards", PageTitle( window ) );
            await Task.CompletedTask;
        }, "boards", "thickness" );
    }
}
