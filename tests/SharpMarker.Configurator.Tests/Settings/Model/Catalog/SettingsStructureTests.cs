using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsStructureTests
{
    [AvaloniaFact]
    public async Task MonitorSwitchingIsAdvancedWhileDrawingCoverageStaysInMonitors( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var advanced = AboutWindowTests.Find<Expander>( window, "settings_card_overlay_advanced" );
            Assert.False( advanced.IsExpanded );
            var coverage = AboutWindowTests.Find<CheckBox>( window, "overlay_useSeveralMonitors" );
            Assert.True( coverage.IsEffectivelyVisible );
            var switching = AboutWindowTests.Find<CheckBox>( window, "overlay_multiMonitor" );
            Assert.False( advanced.IsVisualAncestorOf( switching ) );
            advanced.IsExpanded = true;
            window.UpdateLayout( );
            Assert.True( advanced.IsVisualAncestorOf( switching ) );
            Assert.True( switching.IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [Theory]
    [InlineData( "click highlight preview", "点击高亮 预览", "clickHighlight", "radius" )]
    [InlineData( "input HUD preview", "输入提示 预览", "inputHud", "fontSize" )]
    [InlineData( "spotlight preview", "聚光灯 预览", ConfiguratorSections.Overlay, "spotlightDimOpacity" )]
    public void ChromePreviewsAreSearchableInBothLanguages( string english, string chinese, string section, string key )
    {
        var translated = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        Assert.Contains( SettingsSearch.Find( new( ), english, ConfiguratorText.English ).SelectMany( group => group.Results ), result =>
            result.Section == section && result.Key == key );
        Assert.Contains( SettingsSearch.Find( new( ), chinese, translated ).SelectMany( group => group.Results ), result =>
            result.Section == section && result.Key == key );
    }

    [Fact]
    public void EveryEditableSettingHasALocalisedGroupAndARealBooleanPrerequisite( )
    {
        var config = SettingsDefaults.Serialize( new( ) );
        var chinese = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        foreach ( var (section, node) in config )
        {
            if ( node is not System.Text.Json.Nodes.JsonObject settings )
            {
                continue;
            }

            foreach ( var (key, _) in settings.Where( row => ConfiguratorSettings.HasRow( section, row.Key ) ) )
            {
                var structure = SettingsCatalog.Structure( section, key );
                Assert.True( ConfiguratorText.English.Structure.Groups.ContainsKey( structure.Group ) );
                Assert.True( chinese.Structure.Groups.ContainsKey( structure.Group ) );
                if ( structure.Requires is not { } parent )
                {
                    continue;
                }

                Assert.True( settings.ContainsKey( parent ), section + "." + parent );
                Assert.True( settings[parent] is null || settings[parent]!.AsValue( ).TryGetValue<bool>( out _ ), section + "." + parent );
            }
        }
    }

    [Fact]
    public void PrerequisiteCardsComeAtOrBeforeTheirDependentCardsOnEveryPage( )
    {
        foreach ( var (section, node) in SettingsDefaults.Serialize( new( ) ) )
        {
            if ( node is not System.Text.Json.Nodes.JsonObject settings )
            {
                continue;
            }

            foreach ( var (key, _) in settings.Where( row => ConfiguratorSettings.HasRow( section, row.Key ) ) )
            {
                var child = SettingsCatalog.Structure( section, key );
                if ( child.Requires is not { } parentKey )
                {
                    continue;
                }

                var parent = SettingsCatalog.Structure( section, parentKey );
                Assert.True( SettingsCatalog.OrderOf( parent.Group ) <= SettingsCatalog.OrderOf( child.Group ), section + "." + key );
            }
        }
    }

    [Theory]
    [InlineData( "general" )]
    [InlineData( "enabled" )]
    [InlineData( "show" )]
    public void GroupAndPrerequisiteTextDoesNotCreateUnrelatedRowMatches( string query )
    {
        var matches = SettingsSearch.Find( new( ), query, ConfiguratorText.English ).SelectMany( group => group.Results );
        Assert.DoesNotContain( matches, row => row.Section == "inputHud" && row.Key == "fontSize" );
        Assert.DoesNotContain( matches, row => row.Section == "toolbar" && row.Key == "positionX" );
    }

    [AvaloniaFact]
    public async Task LongPagesHaveSeparateCardsAndSearchNamesTheOwningGroup( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var cards = window.GetVisualDescendants( ).OfType<Border>( ).Where( card => card.Name?.StartsWith( "settings_card_overlay_" ) == true );
            Assert.Contains( cards, card => card.Name == "settings_card_overlay_status" );
            Assert.Contains( cards, card => card.Name == "settings_card_overlay_spotlight" );
            Assert.DoesNotContain( window.GetVisualDescendants( ).OfType<TextBlock>( ), block =>
                block.IsEffectivelyVisible && block.Text?.Contains( "Buffer and scaling", StringComparison.Ordinal ) == true );

            var results = SettingsSearch.Find( new( ), "floating badge", ConfiguratorText.English );
            var row = results.SelectMany( group => group.Results ).Single( row => row.Key == "floatingBadgePosition" );
            Assert.Equal( "Overlay › Badges", row.Breadcrumb );
            Assert.Equal( "Requires Show floating badge", row.Requires );
            Assert.Contains( SettingsSearch.Index( new( ), ConfiguratorText.English ), row =>
                row is { Kind: SearchKind.Group, Section: "overlay", Label: "Badges" } && row.Description.Length > 0 );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var drag = AboutWindowTests.Find<Control>( window, "drawing_shiftDragTool" );
            Assert.Contains( drag.GetVisualAncestors( ).OfType<Border>( ), card => card.Name == "settings_card_drawing_gestures" );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task PermanentOffSwitchDimsEditableChildrenWhileRuntimeSeedsDoNot( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "daemon" );
            var hours = AboutWindowTests.Find<NumericUpDown>( window, "daemon_updateCheckHours" );
            var row = RowWithHint( hours );
            Assert.Equal( .6, row.Opacity );
            Assert.True( hours.IsEffectivelyEnabled );
            hours.Value = 48;
            Assert.Equal( 48, document.Config.Daemon.UpdateCheckHours );
            AboutWindowTests.Find<CheckBox>( window, "daemon_updateCheck" ).IsChecked = true;
            Assert.Equal( 1, row.Opacity );

            EditorTests.SelectSection( window, "inputHud" );
            var size = AboutWindowTests.Find<NumericUpDown>( window, "inputHud_fontSize" );
            Assert.Equal( 1, RowWithHint( size ).Opacity );
            Assert.True( size.IsEffectivelyEnabled );

            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            AboutWindowTests.Find<CheckBox>( window, "boards_panEnabled" ).IsChecked = false;
            SettingsWindowTests.EndFrame( );
            var badge = AboutWindowTests.Find<CheckBox>( window, "boards_showPanBadge" );
            var badgeRow = badge.GetVisualAncestors( ).OfType<Border>( ).First( border => border.ContextMenu is not null );
            Assert.Equal( .6, badgeRow.Opacity );
            Assert.True( badge.IsEffectivelyEnabled );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SearchOpensAdvancedAndChangedCountFollowsEditsAndReset( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "performance" );
            var advanced = AboutWindowTests.Find<Expander>( window, "settings_card_performance_advanced" );
            advanced.IsExpanded = false;
            SettingsSearchWindowTests.Search( window, "bufferCount" );
            var result = AboutWindowTests.Find<Button>( window, "search_result_performance_bufferCount" );
            result.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
            Assert.True( advanced.IsExpanded );
            AboutWindowTests.Find<NumericUpDown>( window, "performance_bufferCount" ).Value = 4;
            Assert.Contains( "1 changed", advanced.Header?.ToString( ) );
            Assert.Equal( 4, document.Config.Performance.BufferCount );
            advanced.IsExpanded = false;
            SettingsSearchWindowTests.Search( window, "changed" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_performance_bufferCount" ) );
            Assert.True( advanced.IsExpanded );
            var number = AboutWindowTests.Find<NumericUpDown>( window, "performance_bufferCount" );
            Assert.True( number.IsKeyboardFocusWithin );
            Assert.True( RowSpotlight.IsShown( number.GetVisualAncestors( ).OfType<Border>( ).First( ) ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( "performance_bufferCount" ) ) );
            Assert.DoesNotContain( "changed", advanced.Header?.ToString( ) );
            Assert.Equal( new AppConfig( ).Performance.BufferCount, document.Config.Performance.BufferCount );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AGroupAndItsNamesakeSettingHaveDistinctSearchTargetsAndTheGroupOpensItsCard( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            SettingsSearchWindowTests.Search( window, "labels" );
            var results = window.GetVisualDescendants( ).OfType<Button>( ).Where( button =>
                button.Name?.StartsWith( "search_result_pdf_", StringComparison.Ordinal ) == true ).ToArray( );
            Assert.Equal( results.Length, results.Select( button => button.Name ).Distinct( ).Count( ) );
            var group = AboutWindowTests.Find<Button>( window, SearchResultsView.ResultName( SearchKind.Group, "pdf", "labels" ) );
            AboutWindowTests.Click( group );
            var card = AboutWindowTests.Find<Border>( window, "settings_card_pdf_labels" );
            Assert.True( RowSpotlight.IsShown( card ) );
            Assert.True( card.IsFocused );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Interface keeps its own controls: theme cards that preview each theme, and a dropdown for reduced motion. No segments.</summary>
    [AvaloniaFact]
    public async Task InterfaceKeepsItsThemeCardsAndMotionDropdown( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, "ui" );
            var motion = AboutWindowTests.Find<ComboBox>( window, "ui_reducedMotion" );
            Assert.True( motion.IsEffectivelyVisible );
            Assert.Empty( motion.GetVisualAncestors( ).OfType<SegmentedChoice>( ) );
            foreach ( var theme in new[] { "Auto", "Dark", "Light" } )
            {
                var card = AboutWindowTests.Find<Button>( window, "ui_theme_card_" + theme );
                Assert.True( card.IsEffectivelyVisible );
                Assert.Empty( card.GetVisualAncestors( ).OfType<SegmentedChoice>( ) );
            }

            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "performance" )]
    [InlineData( "logging" )]
    public async Task TheOnlyCardOnASystemPageOpensExpanded( string section )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, section );
            Assert.True( AboutWindowTests.Find<Expander>( window, "settings_card_" + section + "_advanced" ).IsExpanded );
            await Task.CompletedTask;
        } );
    }

    private static Border RowWithHint( Control field ) => field.GetVisualAncestors( ).OfType<Border>( ).First( row =>
        row.GetVisualDescendants( ).OfType<TextBlock>( ).Any( block => block.Name?.EndsWith( "_requires", StringComparison.Ordinal ) == true ) );
}
