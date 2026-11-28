using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>What the grids mean for the rest of the Toolbar page: generic rows, defaults, counts, resets, search and the draft.</summary>
public sealed class ToolbarLayoutsPageTests
{
    private const string OverridesKey = "layoutOverrides";

    private static readonly string[] GridKeys = ["presets", "quickColors", "shortcutHints", "useIcons"];

    private static readonly AppConfig Overridden = new( )
    {
        Toolbar = new ToolbarConfig( )
            .WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false )
            .WithValueIn( ToolbarLayout.Advanced, ToolbarLayoutSetting.UseIcons, false )
            .WithItemShownIn( ToolbarLayout.Advanced, CommandIds.ToolPen, false )
    };

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    private static void Search( Window window, string text )
    {
        var box = Find<TextBox>( window, EditorNames.SettingsSearch );
        box.Focus( );
        SettingsWindowTests.Type( box, text );
        window.UpdateLayout( );
    }

    private static void OpenFirst( Window window )
    {
        window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
        window.UpdateLayout( );
    }

    [Fact]
    public void TheGridSettingsAndTheOverridesKeyAreNoGenericRowsButTheHiddenItemsAre( )
    {
        var data = SettingsDefaults.Serialize( Overridden );

        Assert.True( data["toolbar"]!.AsObject( ).ContainsKey( OverridesKey ) );
        Assert.False( ToolbarLayoutSettings.IsGenericRow( "toolbar", OverridesKey ) );
        Assert.All( GridKeys, key => Assert.False( ToolbarLayoutSettings.IsGenericRow( "toolbar", key ) ) );
        Assert.True( ToolbarLayoutSettings.IsGenericRow( "toolbar", "hiddenItems" ) );
        Assert.True( ToolbarLayoutSettings.IsGenericRow( "toolbar", "itemOrder" ) );
        Assert.True( ToolbarLayoutSettings.IsGenericRow( "overlay", OverridesKey ) );
        Assert.Equal( OverridesKey, JsonNamingPolicy.CamelCase.ConvertName( nameof( ToolbarConfig.LayoutOverrides ) ) );
    }

    [AvaloniaFact]
    public async Task NoGenericRowMarkerOrSearchResultIsMadeForTheGridSettingsOrTheOverrides( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Overridden );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            var names = window
                .GetVisualDescendants( )
                .OfType<Control>( )
                .Select( control => control.Name )
                .ToArray( );

            Assert.All( GridKeys, key => Assert.DoesNotContain( FieldNames.Of( ToolbarLayoutSettings.Section, key ), names ) );
            Assert.All( GridKeys, key => Assert.DoesNotContain( FieldNames.Modified( FieldNames.Of( ToolbarLayoutSettings.Section, key ) ), names ) );
            Assert.DoesNotContain( names, name => name is not null && name.Contains( OverridesKey, StringComparison.OrdinalIgnoreCase ) );

            var results = SettingsSearch.Index( document.Config, text: ConfiguratorText.English );
            Assert.DoesNotContain( results, result => result.Kind == SearchKind.Setting && (result.Key == OverridesKey || GridKeys.Contains( result.Key )) );
            Assert.DoesNotContain( results, result => result.Text.Contains( OverridesKey, StringComparison.Ordinal ) );
            await Task.CompletedTask;
        } );
    }

    [Fact]
    public void ARowThatDiffersCountsOnceAndTheItemsCountOnceWhateverIsHiddenAnywhere( )
    {
        Assert.Equal( 3, SettingsDefaults.Count( new ConfigSnapshot( Overridden ), SettingsCatalogNames.Toolbar ) );
        Assert.Equal( 3, SettingsDefaults.CountAll( new ConfigSnapshot( Overridden ) ) );
        Assert.Equal( 0, SettingsDefaults.Count( new ConfigSnapshot( new AppConfig( ) ), SettingsCatalogNames.Toolbar ) );

        var two = new AppConfig
        {
            Toolbar = new ToolbarConfig( )
                .WithValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false )
                .WithValueIn( ToolbarLayout.Regular, ToolbarLayoutSetting.Presets, false )
                .WithItemShownEverywhere( CommandIds.ToolPen, false )
                .WithItemShownIn( ToolbarLayout.Simple, "tool.text", false )
        };

        Assert.Equal( 2, SettingsDefaults.Count( new ConfigSnapshot( two ), SettingsCatalogNames.Toolbar ) );

        var off = new AppConfig { Toolbar = new ToolbarConfig( ).WithValueEverywhere( ToolbarLayoutSetting.UseIcons, false ) };

        Assert.Equal( 1, SettingsDefaults.Count( new ConfigSnapshot( off ), SettingsCatalogNames.Toolbar ) );
        Assert.False( SettingsDefaults.IsModified( new ConfigSnapshot( new AppConfig( ) ), SettingsCatalogNames.Toolbar, "hiddenItems" ) );
        Assert.True( SettingsDefaults.IsModified( new ConfigSnapshot( Overridden ), SettingsCatalogNames.Toolbar, "hiddenItems" ) );
    }

    [AvaloniaTheory]
    [InlineData( "show presets shown in each layout", "presets" )]
    [InlineData( "quick colours shown in each", "quickColors" )]
    [InlineData( "shortcut keys shown", "shortcutHints" )]
    [InlineData( "icons shown in each layout", "useIcons" )]
    public async Task SearchOpensTheToolbarPageFocusesTheRowNameAndHighlightsTheRow( string query, string key )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Search( window, query );
            Assert.Contains( SettingsSearch.Find( document.Config, query, text: ConfiguratorText.English ), group => group.Section == "toolbar" );

            OpenFirst( window );

            var focused = window.FocusManager!.GetFocusedElement( ) as Control;
            Assert.Equal( ToolbarNames.LayoutRow( key ), focused!.Name );
            var row = focused
                .GetVisualAncestors( )
                .OfType<Border>( )
                .First( border => border.Name is null && RowSpotlight.IsShown( border ) );

            Assert.True( RowSpotlight.IsShown( row ) );
            Assert.Equal( ToolbarLayout.Regular, document.Config.Toolbar.Layout );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SearchOpensTheCardByItsTitleAndHighlightsItsHeader( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            Search( window, "shown in each layout" );
            AboutWindowTests.Click( Find<Button>( window,
                SearchResultsView.ResultName( SearchKind.Layout, ToolbarLayoutSettings.Section, ToolbarLayoutsSearch.CardKey ) ) );

            window.UpdateLayout( );

            Assert.True( RowSpotlight.IsShown( ( Border ) Find<Border>( window,
                ToolbarNames.Header( ToolbarNames.LayoutsPrefix, ToolbarLayout.Simple ) ).Parent!.Parent! ) );
            Assert.Equal( ToolbarNames.LayoutRow( "presets" ), (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "presets", "Show presets — shown in each layout" )]
    [InlineData( "icons", "Icons — shown in each layout" )]
    [InlineData( "shortcut", "Shortcut keys — shown in each layout" )]
    [InlineData( "quick colours", "Quick colours — shown in each layout" )]
    [InlineData( "simple", "Shown in each layout" )]
    [InlineData( "layout", "Shown in each layout" )]
    public async Task SearchFindsTheGridRowsAndTheCardByTheWordsAPersonTypes( string query, string label )
    {
        await SettingsWindowTests.With( async ( _, document, _ ) =>
        {
            var found = SettingsSearch
                .Find( document.Config, query, ConfiguratorText.English )
                .Where( group => group.Section == "toolbar" )
                .SelectMany( group => group.Results )
                .Select( result => result.Label );

            Assert.Contains( label, found );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "toolbar items" )]
    [InlineData( "hidden items" )]
    public async Task SearchFindsTheItemsGridAndOpensItsShowAllRow( string query )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Overridden );
            window.Rebuild( );
            Search( window, query );
            AboutWindowTests.Click( Find<Button>( window, SearchResultsView.ResultName( SearchKind.Setting, ToolbarLayoutSettings.Section, "hiddenItems" ) ) );
            window.UpdateLayout( );

            var focused = window.FocusManager!.GetFocusedElement( ) as Control;
            Assert.Equal( ToolbarNames.ShowAll, focused!.Name );
            Assert.Contains( focused.GetVisualAncestors( ).OfType<Border>( ), border => RowSpotlight.IsShown( border ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ResetThisPageAndResetToDefaultsClearTheSharedValuesTheOverridesAndTheHiddenLists( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Overridden );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetPage( ToolbarLayoutSettings.Section ) ) );
            Assert.Equal( "Reset 3 settings?", Find<TextBlock>( window,
                EditorNames.ResetPage( ToolbarLayoutSettings.Section ) + ResetPrompt.QuestionSuffix ).Text );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetPage( ToolbarLayoutSettings.Section ) + ResetPrompt.ConfirmSuffix ) );

            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( new ToolbarConfig( ), document.Config.Toolbar );
            Assert.True( Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( "presets" ), ToolbarLayout.Simple ) ).IsChecked );
            Assert.True( Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.ItemRow( CommandIds.ToolPen ), ToolbarLayout.Advanced ) ).IsChecked );

            document.Update( _ => Overridden with { Toolbar = Overridden.Toolbar.WithValueEverywhere( ToolbarLayoutSetting.QuickColors, false ) } );
            window.Rebuild( );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetAll ) );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetAll + ResetPrompt.ConfirmSuffix ) );

            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( new ToolbarConfig( ), document.Config.Toolbar );
            await Task.CompletedTask;
        } );
    }
}
