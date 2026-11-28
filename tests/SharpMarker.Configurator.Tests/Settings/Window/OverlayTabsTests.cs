using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The Overlay page in tabs: opening and monitors, status and badges, the zoom pill, the palette and Help, and presenting. One tab shows at a
/// time, the choice lasts while the window is open, each tab counts its changed settings, and every way to a setting opens its tab.
/// </summary>
public sealed class OverlayTabsTests
{
    private const string Overlay = ConfiguratorSections.Overlay;

    private static ToggleButton Tab( Window window, string tab ) =>
        AboutWindowTests.Find<ToggleButton>( window, GeneratedSettingsPage.TabName( Overlay, tab ) );

    private static bool IsCardShown( Window window, string group ) =>
        AboutWindowTests.Find<Control>( window, StructureNames.CardPrefix + Overlay + NameParts.Separator + group ).IsEffectivelyVisible;

    private static void Click( ToggleButton button ) => button.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

    [AvaloniaFact]
    public async Task ThePageOpensOnItsFirstTabAndShowsOneTabAtATime( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, Overlay );

            Assert.Equal( ["Opening & monitors", "Status & badges", "Zoom pill", "Palette & help", "Presenting"], Titles( window ) );
            Assert.True( Tab( window, SettingsTabNames.Opening ).IsChecked );
            Assert.True( IsCardShown( window, StructureNames.Opening ) );
            Assert.True( IsCardShown( window, StructureNames.Monitors ) );
            Assert.False( IsCardShown( window, StructureNames.Status ) );

            Click( Tab( window, SettingsTabNames.Presenting ) );
            window.UpdateLayout( );

            Assert.True( IsCardShown( window, StructureNames.Laser ) );
            Assert.False( IsCardShown( window, StructureNames.Opening ) );
            Assert.False( Tab( window, SettingsTabNames.Opening ).IsChecked );

            await Task.CompletedTask;
        } );
    }

    private static string[] Titles( Window window ) =>
    [
        .. SettingsCatalog
            .TabsOf( Overlay )
            .Select( tab => (( StackPanel ) Tab( window, tab ).Content!).Children.OfType<TextBlock>( ).Single( ).Text ?? "" )
    ];

    [AvaloniaFact]
    public async Task TheChosenTabStaysThroughARebuild( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, Overlay );
            Click( Tab( window, SettingsTabNames.Status ) );

            (( EditorWindow ) window).Rebuild( );
            window.UpdateLayout( );

            Assert.True( Tab( window, SettingsTabNames.Status ).IsChecked );
            Assert.True( IsCardShown( window, StructureNames.Badges ) );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EachTabCountsItsChangedSettings( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, Overlay );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( Overlay, "multiMonitor" ) ).IsChecked = false;
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( Overlay, "showActiveOutputAlways" ) ).IsChecked = true;
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( Overlay, "showFloatingBadge" ) ).IsChecked = false;
            SettingsWindowTests.EndFrame( );

            Assert.Equal( ["1", "2", "", "", ""], Counts( window ) );
            Assert.Equal( "Status & badges, 2 changed", AutomationProperties.GetName( Tab( window, SettingsTabNames.Status ) ) );
            Assert.Equal( "Zoom pill, 0 changed", AutomationProperties.GetName( Tab( window, SettingsTabNames.Zoom ) ) );

            await Task.CompletedTask;
        } );
    }

    /// <summary>Each tab's changed count, or empty while its badge is hidden.</summary>
    private static string[] Counts( Window window ) =>
    [
        .. SettingsCatalog
            .TabsOf( Overlay )
            .Select( tab => (( StackPanel ) Tab( window, tab ).Content!).Children.OfType<CountBadge>( ).Single( ).Text ?? "" )
    ];

    /// <summary>A search result on another tab opens that tab, and one in the status bar's look unfolds it.</summary>
    [AvaloniaFact]
    public async Task OpeningASearchResultShowsItsTabAndUnfoldsItsCard( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, Overlay );
            Assert.False( IsCardShown( window, StructureNames.StatusLook ) );

            SettingsSearchWindowTests.Search( window, "status bar padding" );
            AboutWindowTests
                .Find<Button>( window, SearchResultsView.ResultName( SearchKind.Setting, Overlay, StatusBarNames.PaddingKey ) )
                .RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

            window.UpdateLayout( );

            Assert.True( Tab( window, SettingsTabNames.Status ).IsChecked );
            var look = AboutWindowTests.Find<Expander>( window, StructureNames.CardPrefix + Overlay + NameParts.Separator + StructureNames.StatusLook );
            Assert.True( look.IsExpanded );
            Assert.True( AboutWindowTests.Find<Control>( window, FieldNames.Of( Overlay, StatusBarNames.PaddingKey ) ).IsEffectivelyVisible );

            await Task.CompletedTask;
        } );
    }

    /// <summary>A language switch keeps the chosen tab and the status bar's look unfolded, so the setting being edited stays in view.</summary>
    [AvaloniaFact]
    public async Task ALanguageSwitchKeepsTheTabAndTheUnfoldedLook( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, Overlay, StatusBarNames.PaddingKey );

            window.ApplyLanguage( ConfiguratorTestText.ForScenario( null ) );
            window.UpdateLayout( );

            var look = AboutWindowTests.Find<Expander>( window, StructureNames.CardPrefix + Overlay + NameParts.Separator + StructureNames.StatusLook );
            Assert.True( Tab( window, SettingsTabNames.Status ).IsChecked );
            Assert.True( look.IsExpanded );
            Assert.True( AboutWindowTests.Find<Control>( window, FieldNames.Of( Overlay, StatusBarNames.PaddingKey ) ).IsEffectivelyVisible );

            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// After a rebuild, Tab from the sidebar enters the page at the chosen tab, not the first, then goes to that tab's first setting, and
    /// Shift+Tab comes back to the chosen tab.
    /// </summary>
    [AvaloniaFact]
    public async Task TabEntersThePageAtTheChosenTabAfterARebuild( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, Overlay );
            Click( Tab( window, SettingsTabNames.Status ) );
            window.Rebuild( );
            window.UpdateLayout( );

            (( Control ) EditorTests.Sections( window ).SelectedItem!).Focus( NavigationMethod.Tab );
            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Equal( GeneratedSettingsPage.TabName( Overlay, SettingsTabNames.Status ), SettingsSearchWindowTests.Focused( window ) );

            window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Equal( FieldNames.Of( Overlay, "showStatusBar" ), SettingsSearchWindowTests.Focused( window ) );

            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Equal( GeneratedSettingsPage.TabName( Overlay, SettingsTabNames.Status ), SettingsSearchWindowTests.Focused( window ) );

            await Task.CompletedTask;
        } );
    }

    /// <summary>Left and Right move between tabs; with Alt they are Back and Forward and leave the tab as it is.</summary>
    [AvaloniaFact]
    public async Task ArrowsMoveBetweenTabsButAltArrowsDoNot( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, Overlay );
            Tab( window, SettingsTabNames.Opening ).Focus( NavigationMethod.Tab );

            window.KeyPress( Key.Right, RawInputModifiers.Alt, PhysicalKey.ArrowRight, null );
            Assert.True( Tab( window, SettingsTabNames.Opening ).IsChecked );

            window.KeyPress( Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null );
            Assert.True( Tab( window, SettingsTabNames.Status ).IsChecked );
            Assert.True( Tab( window, SettingsTabNames.Status ).IsFocused );

            window.KeyPress( Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null );
            window.KeyPress( Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null );
            Assert.True( Tab( window, SettingsTabNames.Presenting ).IsChecked );

            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// The monitors' roles card sits on the first tab with the settings for several monitors, and Changed settings reaches it there from
    /// another tab.
    /// </summary>
    [AvaloniaFact]
    public async Task ChangedSettingsOpensTheMonitorsCardOnTheFirstTab( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with
            {
                Overlay = config.Overlay with { Monitors = new( ) { Roles = [new( ) { Name = "left", Output = "DP-3" }], Toolbar = "left" } }
            } );

            (( EditorWindow ) window).Rebuild( );
            EditorTests.SelectSection( window, Overlay );
            Click( Tab( window, SettingsTabNames.Palette ) );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_overlay_monitors" ) );
            window.UpdateLayout( );

            Assert.True( Tab( window, SettingsTabNames.Opening ).IsChecked );
            Assert.True( AboutWindowTests.Find<Control>( window, MonitorsNames.Toolbar ).IsEffectivelyVisible );
            Assert.Equal( "1", Counts( window )[0] );

            await Task.CompletedTask;
        } );
    }
}
