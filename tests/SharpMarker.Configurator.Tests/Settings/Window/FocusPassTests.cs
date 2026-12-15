using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>A Tab pass through every page: each stop is a usable control that shows a focus indicator, and no control is skipped.</summary>
public sealed class FocusPassTests
{
    private static readonly string[] Pages =
    [
        "overlay", "toolbar", "inputHud", "passthrough", "drawing", "tablet", "presets", "boards", "capture", "pdf", "keybindings",
        "session", "daemon", "background", "performance", "logging"
    ];

    [AvaloniaTheory]
    [InlineData( "overlay" )]
    [InlineData( "toolbar" )]
    [InlineData( "inputHud" )]
    [InlineData( "passthrough" )]
    [InlineData( "drawing" )]
    [InlineData( "tablet" )]
    [InlineData( "boards" )]
    [InlineData( "capture" )]
    [InlineData( "pdf" )]
    [InlineData( "keybindings" )]
    [InlineData( "session" )]
    [InlineData( "daemon" )]
    [InlineData( "background" )]
    [InlineData( "performance" )]
    [InlineData( "logging" )]
    public async Task EveryStopOnASettingsPageIsUsableAndShowsFocus( string page )
    {
        SkipUnavailableBackground( page );

        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, page );
            var pass = new FocusPass( window );
            var stops = pass.Tab( );
            var failures = Failures( pass, stops );

            Assert.True( stops.Count > 3, page + " has too few tab stops: " + stops.Count );
            Assert.True( failures.Length == 0, string.Join( ", ", failures ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EveryStopOnThePresetsPageIsUsableAndShowsFocus( )
    {
        await PresetsTestHost.Run( host =>
        {
            var pass = new FocusPass( host.Window );
            var stops = pass.Tab( );

            Assert.True( stops.Count > 25, "Presets has too few tab stops: " + stops.Count );
            var failures = Failures( pass, stops );

            Assert.True( failures.Length == 0, string.Join( ", ", failures ) );

            return Task.CompletedTask;
        } );
    }

    public static IEnumerable<object[]> AllSections => SettingsSections.Order.Select( section => new object[] { section } );

    [AvaloniaTheory]
    [MemberData( nameof( AllSections ) )]
    public async Task EveryEnabledControlOnAPageIsReachableByTab( string page )
    {
        SkipUnavailableBackground( page );

        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, page );
            if ( page == ConfiguratorSections.Background )
            {
                var shortcuts = AboutWindowTests.Find<Button>( window, BackgroundNames.OpenShortcuts );
                await PathAndSliderControlsTests.WaitForAsync( ( ) => shortcuts.IsEffectivelyEnabled );
            }

            var reached = new FocusPass( window ).Tab( );
            var skipped = Interactive( window )
                .Where( control => !reached.Contains( control ) && !reached.Any( stop => stop.GetVisualAncestors( ).Contains( control ) ) )
                .Where( control => !reached.Any( stop => control.GetVisualAncestors( ).Contains( stop ) ) )
                .Where( control => !IsReachedByArrows( control, reached ) )
                .Select( Describe )
                .ToArray( );

            Assert.True( skipped.Length == 0, string.Join( ", ", skipped ) );
        } );
    }

    private static void SkipUnavailableBackground( string page )
    {
        var unavailable = page == ConfiguratorSections.Background && OperatingSystem.IsMacOS( );

        Assert.SkipWhen( unavailable, "The Mac app replaces the Background page because its Linux service probe cannot run on macOS." );
    }

    [AvaloniaFact]
    public async Task TheConflictPanelsButtonsAreReachableAndShowFocus( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ) );
            window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );
            var pass = new FocusPass( window );
            var stops = pass.Tab( );
            var names = stops.Select( stop => stop.Name ).ToArray( );

            Assert.Contains( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ), names );
            Assert.All( stops.Where( IsConflictButton ), stop => Assert.True( pass.ShowsFocus( stop ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheBoardUndoButtonIsReachableAndShowsFocus( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Boards = new( ) { Templates = Templates } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            BoardGalleryTestActions.Delete( window, "kanban" );
            window.UpdateLayout( );
            var pass = new FocusPass( window );
            var undo = pass.Tab( ).Single( stop => stop.Name == BoardsNames.Undo );

            Assert.True( pass.ShowsFocus( undo ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheFocusCheckNoticesAControlThatShowsNoFocus( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var bare = new Border { Focusable = true, Width = 80, Height = 24, FocusAdorner = null };
            AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content = bare;
            window.UpdateLayout( );
            var pass = new FocusPass( window );

            Assert.False( pass.ShowsFocus( bare ) );
            Assert.True( pass.ShowsFocus( AboutWindowTests.Find<Button>( window, EditorNames.About ) ) );
            await Task.CompletedTask;
        } );
    }

    private static readonly ImmutableArray<BoardTemplateConfig> Templates =
    [
        new( ) { Id = "sprint", Name = "Sprint" },
        new( ) { Id = "kanban", Name = "Kanban" }
    ];

    /// <summary>Whether <paramref name="control"/> is in a group that Tab enters once, at a stop it reached, and the arrow keys move within.</summary>
    private static bool IsReachedByArrows( Control control, List<Control> reached )
    {
        if ( control.Parent is not InputElement group || KeyboardNavigation.GetTabNavigation( group ) != KeyboardNavigationMode.Once )
        {
            return false;
        }

        return reached.Any( stop => stop.Parent == group );
    }

    private static bool IsConflictButton( Control stop ) => stop.Name?.StartsWith( KeybindingNames.Conflict, StringComparison.Ordinal ) == true;

    private static string[] Failures( FocusPass pass, List<Control> stops ) => stops
        .Where( stop => !pass.ShowsFocus( stop ) || !pass.IsUsable( stop ) )
        .Select( Describe )
        .ToArray( );

    private static IEnumerable<Control> Interactive( Window window ) => window
        .GetVisualDescendants( )
        .OfType<Control>( )
        .Where( control => control is Button or ToggleButton or TextBox or ComboBox or Slider or NumericUpDown )
        .Where( control => control is not RepeatButton && control is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Focusable: true } )
        .Where( control => control.GetVisualAncestors( ).OfType<Control>( ).All( ancestor => ancestor is not ComboBox and not NumericUpDown ) );

    private static string Describe( Control control ) => control.GetType( ).Name + ":" + (control.Name ?? control.Parent?.GetType( ).Name);
}
