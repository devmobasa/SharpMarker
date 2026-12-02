using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Toolbar page's "Shown in each layout" card: the grid, its cells, row toggles, the current column, markers and resets.</summary>
public sealed class ToolbarLayoutsCardTests
{
    private static readonly string[] Keys = ["presets", "quickColors", "shortcutHints", "useIcons"];

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    private static CheckBox Cell( Window window, string key, ToolbarLayout layout ) =>
        Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.LayoutRow( key ), layout ) );

    private static Button Label( Window window, string key ) => Find<Button>( window, ToolbarNames.LayoutRow( key ) );

    private static bool[] Row( Window window, string key ) =>
        [.. Layouts.Select( layout => Cell( window, key, layout ).IsChecked == true )];

    private static readonly ToolbarLayout[] Layouts = [ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced];

    private static JsonNode? Overrides( ConfigurationDocument document ) =>
        JsonNode.Parse( JsonSerializer.Serialize( document.Config.Toolbar, ConfigJson.Default.ToolbarConfig ) )!["layoutOverrides"];

    private static string Json( ConfigurationDocument document ) =>
        JsonSerializer.Serialize( document.Config.Toolbar, ConfigJson.Default.ToolbarConfig );

    [AvaloniaFact]
    public async Task TheGridHasAHeaderAndFourRowsWithACheckBoxForEachLayoutNamedForSettingAndLayout( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            Assert.Equal( "Simple", AutomationProperties.GetName( Find<Border>( window,
                ToolbarNames.Header( ToolbarNames.LayoutsPrefix, ToolbarLayout.Simple ) ) ) );
            Assert.Equal( "Regular", AutomationProperties.GetName( Find<Border>( window,
                ToolbarNames.Header( ToolbarNames.LayoutsPrefix, ToolbarLayout.Regular ) ) ) );
            Assert.Equal( "Advanced", AutomationProperties.GetName( Find<Border>( window,
                ToolbarNames.Header( ToolbarNames.LayoutsPrefix, ToolbarLayout.Advanced ) ) ) );
            Assert.Equal( "Show presets in Simple", AutomationProperties.GetName( Cell( window, "presets", ToolbarLayout.Simple ) ) );
            Assert.Equal( "Icons in Advanced", AutomationProperties.GetName( Cell( window, "useIcons", ToolbarLayout.Advanced ) ) );
            Assert.Equal( "Quick colours in every layout", AutomationProperties.GetName( Label( window, "quickColors" ) ) );
            Assert.Equal( "Shortcut keys in every layout", AutomationProperties.GetName( Label( window, "shortcutHints" ) ) );
            Assert.Equal( [true, true, true], Row( window, "presets" ) );
            Assert.Equal( [true, true, true], Row( window, "quickColors" ) );
            Assert.Equal( [false, false, false], Row( window, "shortcutHints" ) );
            Assert.Equal( [true, true, true], Row( window, "useIcons" ) );
            Assert.All( Keys, key => Assert.True( Label( window, key ).Focusable ) );
            Assert.Equal( "Turn off in every layout", ( string ) ToolTip.GetTip( Label( window, "presets" ) )! );
            var hints = Cell( window, "shortcutHints", ToolbarLayout.Simple );
            var enabled = Find<CheckBox>( window, "toolbar_enabled" );
            enabled.IsChecked = false;
            Assert.Contains( hints.GetVisualAncestors( ), control => control.Opacity == .6 );
            Assert.True( hints.IsEffectivelyEnabled );
            Cell( window, "useIcons", ToolbarLayout.Simple ).IsChecked = false;
            hints.IsChecked = true;
            Assert.True( document.Config.Toolbar.ValueIn( ToolbarLayout.Simple, ToolbarLayoutSetting.ShortcutHints ) );
            enabled.IsChecked = true;
            Assert.DoesNotContain( hints.GetVisualAncestors( ), control => control.Opacity < 1 );
            var result = ToolbarLayoutsSearch.Items( ConfiguratorText.English ).Single( result => result.Key == "shortcutHints" );
            Assert.Equal( "Requires Enabled", result.Requires );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "presets", ToolbarLayout.Simple, "simple" )]
    [InlineData( "quickColors", ToolbarLayout.Regular, "regular" )]
    [InlineData( "shortcutHints", ToolbarLayout.Advanced, "advanced" )]
    [InlineData( "useIcons", ToolbarLayout.Simple, "simple" )]
    public async Task ACellWritesOnlyItsLayoutsOverrideAndTheMajorityStaysShared( string key, ToolbarLayout layout, string stored )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.DoesNotContain( "layoutOverrides", Json( document ), StringComparison.Ordinal );

            var shared = Cell( window, key, layout ).IsChecked == true;

            Cell( window, key, layout ).IsChecked = !shared;

            var value = shared ? "false" : "true";
            Assert.Equal( "{\"" + stored + "\":{\"" + key + "\":" + value + "}}", Overrides( document )!.ToJsonString( ) );
            Assert.Equal( shared ? 2 : 1, Row( window, key ).Count( on => on ) );
            Assert.Equal( shared, JsonNode.Parse( Json( document ) )![key]!.GetValue<bool>( ) );

            Cell( window, key, layout ).IsChecked = shared;

            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.DoesNotContain( "layoutOverrides", Json( document ), StringComparison.Ordinal );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task WhenTwoLayoutsAgreeTheirValueBecomesSharedAndTheOddOneOutKeepsTheOverride( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            Cell( window, "presets", ToolbarLayout.Simple ).IsChecked = false;
            Cell( window, "presets", ToolbarLayout.Regular ).IsChecked = false;

            Assert.Equal( "{\"advanced\":{\"presets\":true}}", Overrides( document )!.ToJsonString( ) );
            Assert.False( JsonNode.Parse( Json( document ) )!["presets"]!.GetValue<bool>( ) );
            Assert.Equal( [false, false, true], Row( window, "presets" ) );
            Assert.Equal( [true, true, true], Row( window, "quickColors" ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheRowNameTurnsTheWholeRowOnUnlessEveryLayoutHasItOnAndThenOff( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Cell( window, "useIcons", ToolbarLayout.Simple ).IsChecked = false;
            Assert.Equal( "Turn on in every layout", ( string ) ToolTip.GetTip( Label( window, "useIcons" ) )! );

            AboutWindowTests.Click( Label( window, "useIcons" ) );

            Assert.Equal( [true, true, true], Row( window, "useIcons" ) );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( "Turn off in every layout", ( string ) ToolTip.GetTip( Label( window, "useIcons" ) )! );

            AboutWindowTests.Click( Label( window, "useIcons" ) );

            Assert.Equal( [false, false, false], Row( window, "useIcons" ) );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.False( document.Config.Toolbar.UseIcons );
            Assert.Equal( [true, true, true], Row( window, "presets" ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheConfiguredLayoutsColumnIsMarkedCurrentAndFollowsTheLayoutSetting( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.True( Find<TextBlock>( window, ToolbarNames.Current( ToolbarNames.LayoutsPrefix, ToolbarLayout.Regular ) ).IsVisible );
            Assert.False( Find<TextBlock>( window, ToolbarNames.Current( ToolbarNames.LayoutsPrefix, ToolbarLayout.Simple ) ).IsVisible );
            Assert.False( Find<TextBlock>( window, ToolbarNames.Current( ToolbarNames.LayoutsPrefix, ToolbarLayout.Advanced ) ).IsVisible );
            Assert.NotNull( Find<Border>( window, ToolbarNames.Header( ToolbarNames.LayoutsPrefix, ToolbarLayout.Regular ) ).Background );
            Assert.Null( Find<Border>( window, ToolbarNames.Header( ToolbarNames.LayoutsPrefix, ToolbarLayout.Simple ) ).Background );
            Assert.NotNull( Tint( window, "presets", ToolbarLayout.Regular ).Background );
            Assert.Null( Tint( window, "presets", ToolbarLayout.Simple ).Background );

            Find<ComboBox>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "layout" ) ).SelectedItem = "Simple";

            Assert.Equal( ToolbarLayout.Simple, document.Config.Toolbar.Layout );
            Assert.True( Find<TextBlock>( window, ToolbarNames.Current( ToolbarNames.LayoutsPrefix, ToolbarLayout.Simple ) ).IsVisible );
            Assert.False( Find<TextBlock>( window, ToolbarNames.Current( ToolbarNames.LayoutsPrefix, ToolbarLayout.Regular ) ).IsVisible );
            Assert.NotNull( Tint( window, "presets", ToolbarLayout.Simple ).Background );
            Assert.Null( Tint( window, "presets", ToolbarLayout.Regular ).Background );
            Assert.NotNull( Tint( window, "useIcons", ToolbarLayout.Simple ).Background );
            await Task.CompletedTask;
        } );
    }

    private static Border Tint( Window window, string key, ToolbarLayout layout ) => ( Border ) Cell( window, key, layout ).Parent!;

    [AvaloniaFact]
    public async Task ARowThatDiffersFromTheDefaultsShowsTheMarkerAndItsResetSetsTheDefaultInEveryLayout( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var dot = Find<Control>( window, FieldNames.Modified( ToolbarNames.LayoutRow( "presets" ) ) );
            var reset = Find<Button>( window, FieldNames.Reset( ToolbarNames.LayoutRow( "presets" ) ) );
            Assert.False( dot.IsVisible );
            Assert.False( reset.IsVisible );

            Cell( window, "presets", ToolbarLayout.Advanced ).IsChecked = false;

            Assert.True( dot.IsVisible );
            Assert.True( reset.IsVisible );
            Assert.False( Find<Control>( window, FieldNames.Modified( ToolbarNames.LayoutRow( "quickColors" ) ) ).IsVisible );
            Assert.Equal( "Reset to default: On", ( string ) ToolTip.GetTip( reset )! );

            AboutWindowTests.Click( reset );

            Assert.Equal( [true, true, true], Row( window, "presets" ) );
            Assert.False( dot.IsVisible );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( ToolbarNames.LayoutRow( "presets" ), (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );

            AboutWindowTests.Click( Label( window, "presets" ) );

            Assert.True( dot.IsVisible );
            Assert.Equal( [false, false, false], Row( window, "presets" ) );

            AboutWindowTests.Click( reset );

            Assert.Equal( [true, true, true], Row( window, "presets" ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task EditsAreDraftEditsThatTheFileAndTheSaveBarSeeAndDiscardTakesBack( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.Equal( ConfiguratorText.English.Editor.Saved, Find<TextBlock>( window, EditorNames.SaveState ).Text );

            Cell( window, "presets", ToolbarLayout.Simple ).IsChecked = false;

            Assert.Equal( ConfiguratorText.English.Editor.Unsaved, Find<TextBlock>( window, EditorNames.SaveState ).Text );
            Assert.True( Find<Button>( window, EditorNames.Save ).IsVisible );
            Assert.False( document.Config.Toolbar.ForLayout( ToolbarLayout.Simple ).Presets );
            Assert.True( document.Config.Toolbar.ForLayout( ToolbarLayout.Regular ).Presets );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.Discard ) );
            await AboutWindowTests.Settle( );

            Assert.Equal( ConfiguratorText.English.Editor.Saved, Find<TextBlock>( window, EditorNames.SaveState ).Text );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( [true, true, true], Row( window, "presets" ) );
        } );
    }
}
