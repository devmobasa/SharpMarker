using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.SettingsSearchWindowTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Back and Forward between the search results and an opened result, which keeps the query, and the sidebar's scopes while the box has
/// text: the keys, the mouse's side buttons, the Back button, the recorder taking those inputs first, and the accessible names.
/// </summary>
public sealed class SettingsSearchNavigationTests
{
    private const string Thickness = "thickness";

    private static readonly Point Elsewhere = new( 5, 5 );

    private static string ThicknessResult => SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, "defaultThickness" );

    private static Button Back( Window window ) => AboutWindowTests.Find<Button>( window, EditorNames.BackToResults );

    private static ListBox Scopes( Window window ) => AboutWindowTests.Find<ListBox>( window, EditorNames.SearchScopes );

    private static ScrollViewer Page( Window window ) => AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );

    private static void Open( Window window, string result )
    {
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, result ) );
        window.UpdateLayout( );
    }

    private static string?[] ScopeNames( Window window ) =>
    [
        .. Scopes( window )
            .Items.OfType<ListBoxItem>( )
            .Select( AutomationProperties.GetName )
    ];

    private static object? ChosenScope( Window window ) => (( ListBoxItem ) Scopes( window ).SelectedItem!).Tag;

    private static void ClickScope( Window window, string name )
    {
        var item = AboutWindowTests.Find<ListBoxItem>( window, name );
        var centre = item.TranslatePoint( new Point( item.Bounds.Width / 2, item.Bounds.Height / 2 ), window )!.Value;
        window.MouseDown( centre, MouseButton.Left );
        window.MouseUp( centre, MouseButton.Left );
        window.UpdateLayout( );
    }

    private static string[] ShownResults( Window window ) =>
    [
        .. window
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Where( button => button.Name?.StartsWith( SearchResultsView.ResultPrefix, StringComparison.Ordinal ) == true )
            .Select( button => button.Name! )
    ];

    private static bool ShowsText( Window window, string text ) => window
        .GetVisualDescendants( )
        .OfType<TextBlock>( )
        .Any( block => block.Text == text && block.IsEffectivelyVisible );

    private static void AltArrow( Window window, Key key, PhysicalKey physical ) => Press( window, key, physical, RawInputModifiers.Alt );

    [AvaloniaFact]
    public async Task OpeningAResultKeepsTheQueryAndShowsABackButtonAboveThePage( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            Assert.False( Back( window ).IsEffectivelyVisible );

            Open( window, ThicknessResult );

            Assert.Equal( "Drawing", PageTitle( window ) );
            Assert.Equal( Thickness, Box( window ).Text );
            Assert.True( Back( window ).IsEffectivelyVisible );
            Assert.True( Scopes( window ).IsEffectivelyVisible );
            Assert.False( EditorTests.Sections( window ).IsEffectivelyVisible );
            Assert.Equal( "Back to results", AutomationProperties.GetName( Back( window ) ) );
            Assert.Equal( "Back to results (Alt+Left). Alt+Right opens the result again.", ToolTip.GetTip( Back( window ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AWholeSectionResultOpensItsPageWithBackFocused( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, "click highlight" );

            Open( window, SearchResultsView.ResultName( SearchKind.Section, "clickHighlight", "clickHighlight" ) );

            Assert.Equal( "Click highlight", PageTitle( window ) );
            Assert.Equal( EditorNames.BackToResults, Focused( window ) );

            Press( window, Key.Enter, PhysicalKey.Enter );
            window.UpdateLayout( );

            Assert.True( ResultsShown( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task BackReturnsToTheResultsAsTheyWereScrolledWithTheOpenedResultFocused( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            window.Height = 440;
            Search( window, "pen" );
            var last = ShownResults( window )[^1];
            PageScroll.BringIntoView( AboutWindowTests.Find<Button>( window, last ) );
            var offset = Page( window ).Offset;
            Assert.True( offset.Y > 0 );

            Open( window, last );
            Assert.False( ResultsShown( window ) );
            AboutWindowTests.Click( Back( window ) );
            window.UpdateLayout( );

            Assert.True( ResultsShown( window ) );
            Assert.Equal( "pen", Box( window ).Text );
            Assert.Equal( offset, Page( window ).Offset );
            Assert.Equal( last, Focused( window ) );
            Assert.False( Back( window ).IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AltLeftGoesBackAndAltRightOpensTheResultAgainAndSpotlightsItsRow( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            Open( window, ThicknessResult );

            AltArrow( window, Key.Left, PhysicalKey.ArrowLeft );
            window.UpdateLayout( );
            Assert.True( ResultsShown( window ) );
            Assert.Equal( ThicknessResult, Focused( window ) );

            AltArrow( window, Key.Right, PhysicalKey.ArrowRight );
            window.UpdateLayout( );

            var field = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            Assert.Equal( "Drawing", PageTitle( window ) );
            Assert.True( field.IsKeyboardFocusWithin );
            Assert.Contains( field.GetVisualAncestors( ).OfType<Border>( ), RowSpotlight.IsShown );
            Assert.True( Back( window ).IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheMouseBackAndForwardButtonsNavigate( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            Open( window, ThicknessResult );

            window.MouseDown( Elsewhere, MouseButton.XButton1 );
            window.MouseUp( Elsewhere, MouseButton.XButton1 );
            window.UpdateLayout( );
            Assert.True( ResultsShown( window ) );

            window.MouseDown( Elsewhere, MouseButton.XButton2 );
            window.MouseUp( Elsewhere, MouseButton.XButton2 );
            window.UpdateLayout( );
            Assert.Equal( "Drawing", PageTitle( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EditingTheQueryClearsForward( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            Open( window, ThicknessResult );
            AltArrow( window, Key.Left, PhysicalKey.ArrowLeft );

            Search( window, "default thickness" );
            AltArrow( window, Key.Right, PhysicalKey.ArrowRight );
            window.MouseDown( Elsewhere, MouseButton.XButton2 );
            window.UpdateLayout( );

            Assert.True( ResultsShown( window ) );
            Assert.Equal( "default thickness", Box( window ).Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "mouse", "MouseBack" )]
    [InlineData( "keys", "Alt+ArrowLeft" )]
    public async Task WhileAShortcutRecordsTheBackInputsRecordAndNeverNavigate( string input, string chord )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Search( window, CommandIds.ToolPen );
            Open( window, SearchResultsView.ResultName( SearchKind.Command, ConfiguratorSections.Keybindings, CommandIds.ToolPen ) );
            await AboutWindowTests.Settle( );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ) );

            if ( input == "mouse" )
            {
                window.MouseDown( Elsewhere, MouseButton.XButton1 );
            }
            else
            {
                AltArrow( window, Key.Left, PhysicalKey.ArrowLeft );
            }

            window.UpdateLayout( );

            Assert.Contains( chord, document.Config.Keybindings[new CommandId( CommandIds.ToolPen )] );
            Assert.Equal( "Keybindings", PageTitle( window ) );
            Assert.False( ResultsShown( window ) );
            Assert.True( Back( window ).IsEffectivelyVisible );
        } );
    }

    [AvaloniaFact]
    public async Task TheSidebarListsOnlyTheSectionsWithResultsUnderAllResultsWithTheirCounts( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Search( window, Thickness );

            var groups = SettingsSearch.Find( document.Config, Thickness, ConfiguratorText.English );
            var total = groups.Sum( group => group.Results.Length );
            string[] expected =
            [
                $"All results, {total} results",
                .. groups.Select( group => $"{group.Title}, {group.Results.Length} result{(group.Results.Length == 1 ? "" : "s")}" )
            ];

            Assert.True( Scopes( window ).IsEffectivelyVisible );
            Assert.False( EditorTests.Sections( window ).IsEffectivelyVisible );
            Assert.Equal( expected, ScopeNames( window ) );
            Assert.Null( ChosenScope( window ) );
            Assert.Equal( "Results by section", AutomationProperties.GetName( Scopes( window ) ) );
            Assert.True( AboutWindowTests.Find<ListBoxItem>( window, EditorNames.SearchScope( "drawing" ) ).IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ChoosingASectionLimitsTheResultsAndAllResultsLiftsTheLimit( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Search( window, Thickness );
            var everything = ShownResults( window );
            var drawing = SettingsSearch
                .Find( document.Config, Thickness, ConfiguratorText.English )
                .Single( group => group.Section == "drawing" );

            ClickScope( window, EditorNames.SearchScope( "drawing" ) );

            Assert.Equal( "drawing", ChosenScope( window ) );
            Assert.All( ShownResults( window ), name => Assert.StartsWith( "search_result_drawing_", name, StringComparison.Ordinal ) );
            Assert.Equal( drawing.Results.Length, ShownResults( window ).Length );
            Assert.True( ShowsText( window, $"Drawing · {drawing.Results.Length} result{(drawing.Results.Length == 1 ? "" : "s")}" ) );

            ClickScope( window, EditorNames.SearchScopeAll );

            Assert.Null( ChosenScope( window ) );
            Assert.Equal( everything, ShownResults( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheArrowKeysMoveBetweenScopesAndLimitTheResults( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Search( window, Thickness );
            var first = SettingsSearch
                .Find( document.Config, Thickness, ConfiguratorText.English )[0];

            Assert.True( AboutWindowTests.Find<ListBoxItem>( window, EditorNames.SearchScopeAll ).Focus( NavigationMethod.Tab ) );
            Press( window, Key.Down, PhysicalKey.ArrowDown );
            window.UpdateLayout( );

            Assert.Equal( first.Section, ChosenScope( window ) );
            Assert.Equal( first.Results.Length, ShownResults( window ).Length );
            Assert.Equal( EditorNames.SearchScope( first.Section ), Focused( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ClearingTheBoxRestoresTheSectionsAndTheNextSearchStartsWithEveryResult( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            ClickScope( window, EditorNames.SearchScope( "drawing" ) );

            Box( window ).Focus( );
            Press( window, Key.Escape, PhysicalKey.Escape );
            window.UpdateLayout( );

            Assert.True( EditorTests.Sections( window ).IsEffectivelyVisible );
            Assert.False( Scopes( window ).IsEffectivelyVisible );

            Search( window, Thickness );
            Assert.Null( ChosenScope( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ClearingTheBoxWhileAResultIsOpenKeepsItsPageWhereItIs( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            window.Height = 440;
            Search( window, "update check interval" );
            Press( window, Key.Enter, PhysicalKey.Enter );
            window.UpdateLayout( );
            var offset = Page( window ).Offset;
            Assert.True( offset.Y > 0 );

            SettingsWindowTests.Type( Box( window ), "" );
            window.UpdateLayout( );

            Assert.Equal( "Daemon", PageTitle( window ) );
            Assert.Equal( offset, Page( window ).Offset );
            Assert.False( Back( window ).IsEffectivelyVisible );
            Assert.True( EditorTests.Sections( window ).IsEffectivelyVisible );
            Assert.Equal( "daemon", (( ListBoxItem ) EditorTests.Sections( window ).SelectedItem!).Tag );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AnEditedQueryKeepsAScopeWithResultsAndLiftsOneWithout( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Assert.DoesNotContain( SettingsSearch.Find( document.Config, "pdf", ConfiguratorText.English ), group => group.Section == "drawing" );
            Search( window, Thickness );
            ClickScope( window, EditorNames.SearchScope( "drawing" ) );

            Search( window, "default thickness" );
            Assert.Equal( "drawing", ChosenScope( window ) );

            Search( window, "pdf" );
            Assert.Null( ChosenScope( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ChoosingTheScopeAgainWhileAResultIsOpenReturnsToItsResults( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            ClickScope( window, EditorNames.SearchScope( "drawing" ) );
            Open( window, ThicknessResult );
            Assert.False( ResultsShown( window ) );

            ClickScope( window, EditorNames.SearchScope( "drawing" ) );

            Assert.True( ResultsShown( window ) );
            Assert.Equal( "drawing", ChosenScope( window ) );
            Assert.False( Back( window ).IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task OpeningAResultSpotlightsItsRowAndEveryInputEndsIt( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var clock = ManualSpotlightClock.Attach( window );
            Search( window, Thickness );
            Open( window, ThicknessResult );
            clock.Advance( SpotlightTimeline.Arrival );

            var spotlight = RowSpotlight.Of( window );
            var field = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            Assert.Equal( SpotlightPhase.Holding, spotlight.Phase );
            Assert.Contains( spotlight.Target!, field.GetVisualAncestors( ) );
            Assert.Equal( window.Bounds.Size, spotlight.Layer.Bounds.Size );

            window.MouseWheel( new Point( 600, 300 ), new Vector( 0, -1 ) );

            Assert.Equal( SpotlightPhase.Ended, spotlight.Phase );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheScopesAndTheBackButtonSpeakTheSelectedLanguage( )
    {
        var chinese = ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese, new UiLanguageEnvironment( ) );
        await SettingsWindowTests.WithText( chinese, async ( window, _, _ ) =>
        {
            Search( window, Thickness );
            Assert.StartsWith( "全部结果，", ScopeNames( window )[0], StringComparison.Ordinal );

            Open( window, ThicknessResult );

            Assert.Equal( "返回搜索结果", AutomationProperties.GetName( Back( window ) ) );
            Assert.True( ShowsText( window, "返回搜索结果" ) );
            await Task.CompletedTask;
        } );
    }
}
