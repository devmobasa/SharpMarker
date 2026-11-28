using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders every Settings section, and the save bar, search, recording and focus states, with Skia at 1x, 2x and, for key states, 5/3. With
/// <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> set, each frame is also saved there as a PNG for review.
/// </summary>
public sealed partial class SettingsScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( "Interface" )]
    [InlineData( "Overlay" )]
    [InlineData( "Toolbar" )]
    [InlineData( "Input HUD" )]
    [InlineData( "Click highlight" )]
    [InlineData( "Drawing" )]
    [InlineData( "Tablet" )]
    [InlineData( "Capture" )]
    [InlineData( "PDF export" )]
    [InlineData( "Daemon" )]
    [InlineData( "Performance" )]
    [InlineData( "Session" )]
    [InlineData( "Boards" )]
    [InlineData( "Keybindings" )]
    [InlineData( "Logging" )]
    public async Task EachSectionRendersTheWholeWindow( string section )
    {
        await Render( "settings-" +
                      section
                          .ToLowerInvariant( )
                          .Replace( ' ', '-' ), ( window, _ ) =>
        {
            EditorTests.SelectSection( window, SectionId( section ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( "unsaved" )]
    [InlineData( "focus-sections" )]
    [InlineData( "focus-page" )]
    [InlineData( "closing" )]
    [InlineData( "narrow" )]
    [InlineData( "wide" )]
    [InlineData( "colors" )]
    [InlineData( "boards" )]
    [InlineData( "boards-narrow" )]
    [InlineData( "search" )]
    [InlineData( "search-empty" )]
    [InlineData( "search-scoped" )]
    [InlineData( "search-opened" )]
    [InlineData( "spotlight-still" )]
    [InlineData( "modified" )]
    [InlineData( "reset-page" )]
    [InlineData( "reset-all" )]
    [InlineData( "reset-page-narrow" )]
    [InlineData( "diagnostics" )]
    [InlineData( "diagnostics-narrow" )]
    public async Task EachStateRendersTheWholeWindow( string state )
    {
        await Render( "settings-state-" + state, async ( window, document ) =>
        {
            switch ( state )
            {
                case "unsaved":
                    EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
                    AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) )
                        .Value = 12;

                    AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) )
                        .SelectedItem = "blue";

                    break;
                case "focus-sections":
                    Focus( window, "Overlay" );
                    window.KeyPress( Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null );

                    break;
                case "focus-page":
                    Focus( window, "Toolbar" );
                    window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
                    window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );

                    break;
                case "closing":
                    document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 9 } } );
                    window.Close( );

                    break;
                case "narrow":
                    window.Width = window.MinWidth;
                    window.Height = window.MinHeight;
                    EditorTests.SelectSection( window, "capture" );

                    break;
                case "wide":
                    window.Width = 1440;
                    window.Height = 900;
                    EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );

                    break;
                case "colors":
                    EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
                    AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) )
                        .IsDropDownOpen = true;

                    break;
                case "search" or "search-empty":
                    AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch )
                        .Text = state == "search" ? "pen" : "zzzq";

                    break;
                case "search-scoped":
                    Scoped( window );

                    break;
                case "search-opened" or "spotlight-still":
                    Spotlit( window, state == "spotlight-still" );

                    break;
                case "diagnostics" or "diagnostics-narrow":
                    await ShowDiagnostics( window, state == "diagnostics-narrow" );

                    break;
                case "modified" or "reset-page" or "reset-all" or "reset-page-narrow":
                    Modify( window, state );

                    break;
                case "boards" or "boards-narrow":
                    window.Width = state == "boards" ? 1100 : window.MinWidth;
                    window.Height = 1500;
                    document.Update( config => config with
                    {
                        Boards = new( )
                        {
                            Start = "kanban",
                            Templates =
                            [
                                new( ) { Id = "overlay", Name = "Desktop", Pinned = true },
                                new( )
                                {
                                    Id = "kanban",
                                    Name = "Kanban",
                                    Color = "#203040",
                                    Paper = "grid",
                                    Spacing = 48,
                                    PenColor = "#ffd166"
                                }
                            ]
                        }
                    } );

                    window.Rebuild( );
                    EditorTests.SelectSection( window, ConfiguratorSections.Boards );
                    BoardGalleryTestActions.Select( window, "overlay" );
                    AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 0, BoardsNames.Name ) )
                        .Text = "";

                    break;
            }

            await AboutWindowTests.Settle( );
        } );
    }

    /// <summary>Searches "pen" and limits the results to Drawing in the sidebar.</summary>
    private static void Scoped( EditorWindow window )
    {
        AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch )
            .Text = "pen";

        window.UpdateLayout( );
        AboutWindowTests.Find<ListBox>( window, EditorNames.SearchScopes )
            .SelectedItem = AboutWindowTests.Find<ListBoxItem>( window, EditorNames.SearchScope( "drawing" ) );
    }

    /// <summary>Opens the Default thickness result and holds its spotlight; with reduced motion, its still outline.</summary>
    private static void Spotlit( EditorWindow window, bool reducedMotion )
    {
        var clock = ManualSpotlightClock.Attach( window, reducedMotion );
        AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch )
            .Text = "thickness";

        window.UpdateLayout( );
        AboutWindowTests.Click(
            AboutWindowTests.Find<Button>( window, SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, "defaultThickness" ) ) );

        clock.Advance( SpotlightTimeline.Arrival );
    }

    /// <summary>The Diagnostics page with a fixed report, so the frame shows every status glyph and never this machine.</summary>
    private static async Task ShowDiagnostics( EditorWindow window, bool narrow )
    {
        window.Width = narrow ? window.MinWidth : window.Width;
        window.Height = 1400;
        window.DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) with
        {
            CommandsReceived = new( ReceivedCommandsState.Available,
                [new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.ActivationSocket, "toggle", null ),
                    new( DateTimeOffset.UnixEpoch, ReceivedCommandSource.Tray, "copy_shapes", "Select an object first" )] )
        } );
        EditorTests.SelectSection( window, "diagnostics" );
        for ( var attempt = 0; attempt < 200 && !IsDiagnosticsLoaded( window ); attempt++ )
        {
            await AboutWindowTests.Settle( );
        }

        Assert.True( IsDiagnosticsLoaded( window ) );
    }

    private static bool IsDiagnosticsLoaded( EditorWindow window ) => AboutWindowTests
        .Find<Button>( window, DiagnosticsNames.CopyDebugInfo ).IsEnabled;

    /// <summary>Changes a few Drawing settings, then asks one of the reset questions.</summary>
    private static void Modify( EditorWindow window, string state )
    {
        window.Width = state == "reset-page-narrow" ? window.MinWidth : window.Width;
        window.Height = 900;
        EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
        AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) )
            .Value = 12;

        AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) )
            .SelectedItem = "blue";

        AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontSize" ) )
            .Value = 32;

        if ( state != "modified" )
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, state == "reset-all" ? EditorNames.ResetAll : EditorNames.ResetPage( "drawing" ) ) );
        }
    }

    private static string SectionId( string caption ) => caption switch
    {
        "Overlay" => "overlay",
        "Toolbar" => "toolbar",
        "Input HUD" => "inputHud",
        "Click highlight" => "clickHighlight",
        "Passthrough" => "passthrough",
        "Drawing" => "drawing",
        "Tablet" => "tablet",
        "Presets & colours" => "presets",
        "Boards" => "boards",
        "Capture" => "capture",
        "PDF export" => "pdf",
        "Keybindings" => "keybindings",
        "Session" => "session",
        "Daemon" => "daemon",
        "Interface" => "ui",
        "Background" => "background",
        "Performance" => "performance",
        "Logging" => "logging",
        "Diagnostics" => "diagnostics",
        _ => throw new ArgumentOutOfRangeException( nameof( caption ) )
    };

    private static void Focus( Window window, string caption )
    {
        EditorTests.SelectSection( window, SectionId( caption ) );
        var item = EditorTests
            .Sections( window )
            .Items.OfType<ListBoxItem>( )
            .Single( item => Equals( item.Tag, SectionId( caption ) ) );

        Assert.True( item.Focus( NavigationMethod.Tab ) );
    }

    internal static async Task Render( string name, Func<EditorWindow, ConfigurationDocument, Task> arrange, HyprlandKeySource? hyprland = null,
        ConfiguratorText? text = null )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-settings-shot-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text ?? ConfiguratorText.English, ConfiguratorLanguages.Shipped, hyprland: hyprland );
            window.Show( );
            window.Rebuild( );
            window.UpdateLayout( );
            try
            {
                await arrange( window, document );
                window.UpdateLayout( );
                await ScreenshotScales.CaptureAll( window, name );
            }
            finally
            {
                document.Update( _ => new AppConfig( ) );
                Assert.True( await document.SaveAsync( ) );
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
