using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ShortcutSettingsActionsTests
{
    private const string ShortcutField = "daemon_toggleShortcut";

    private const int ChineseLanguageIndex = 2;

    private const double WidthToleranceDips = 0.5;

    [AvaloniaTheory]
    [InlineData( "Ctrl+Alt+X" )]
    [InlineData( "Ctrl+Alt+x" )]
    [InlineData( "<Ctrl><Alt>x" )]
    [InlineData( "CTRL+ALT+x" )]
    [InlineData( "Super+Page_Up" )]
    [InlineData( "Super+F35" )]
    [InlineData( "Super+bracketright" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task TypedSyntaxSavesOneGtkPreferenceAndAppliesItToTheDesktop( string draft )
    {
        var desktop = new FakeShortcutDesktop( );
        var expected = "<Ctrl><Alt>x";
        if ( draft.StartsWith( "Super+", StringComparison.Ordinal ) )
        {
            expected = "<Super>" + draft["Super+".Length..];
        }

        await RunShortcutWindow( desktop, async host =>
        {
            host.Type( ShortcutField, draft );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );
            Assert.Equal( expected, new ConfigurationStore( host.Paths ).Load( ).Config.Daemon.ToggleShortcut );
            Assert.Equal( draft, host.Find<TextBox>( ShortcutField ).Text );

            host.Click( ShortcutSettingsActions.ApplyName );
            await PresetsTestHost.UntilAsync( ( ) => desktop.Writes > 0 );
            Assert.Equal( "'" + expected + "'", desktop.Binding );
        } );
    }

    [AvaloniaTheory]
    [InlineData( false, "Ctrl+Alt+X+Y" )]
    [InlineData( true, "Ctrl+Alt+X+Y" )]
    [InlineData( false, "Super+0x123456" )]
    [InlineData( true, "Super+0x123456" )]
    [InlineData( false, "Super+XF86Clear" )]
    [InlineData( true, "Super+XF86Clear" )]
    [InlineData( false, "Super+XF86Select" )]
    [InlineData( true, "Super+XF86Select" )]
    [InlineData( false, "Super+XF86AudioPlay" )]
    [InlineData( true, "Super+XF86AudioPlay" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task MalformedDraftShowsInlineErrorAndNeitherSavePathWritesTheSettings( bool chinese, string draft )
    {
        var desktop = new FakeShortcutDesktop( );
        await RunShortcutWindow( desktop, async host =>
        {
            var original = File.ReadAllBytes( host.Paths.Config );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Pending palette" );
            EditorTests.SelectSection( host.Window, ToggleShortcut.Section );
            host.Type( ShortcutField, draft );
            var field = host.Find<TextBox>( ShortcutField );
            Assert.True( DataValidationErrors.GetHasErrors( field ) );
            var expected = "Invalid shortcut. Use A-Z, 0-9, F1-F35, space, Return, Tab, Escape, BackSpace, Delete, Insert, Home, End, Page_Up, Page_Down, " +
                "Up, Down, Left, Right, Print, Pause, plus, minus, equal, comma, period, slash, backslash, semicolon, " +
                "apostrophe, grave, bracketleft, bracketright. " +
                "Modifiers: Ctrl, Shift, Alt, Super. Leave blank to use the default.";
            if ( chinese )
            {
                expected = "快捷键无效。可用按键：A-Z、0-9、F1-F35、space、Return、Tab、Escape、BackSpace、Delete、Insert、Home、End、Page_Up、Page_Down、" +
                    "Up、Down、Left、Right、Print、Pause、plus、minus、equal、comma、period、slash、backslash、semicolon、apostrophe、grave、bracketleft、bracketright。" +
                    "组合键：Ctrl、Shift、Alt、Super。留空使用默认快捷键。";
            }

            Assert.Contains( expected, DataValidationErrors.GetErrors( field )!.Cast<string>( ) );
            Assert.Equal( "<Super>g", host.Document.Config.Daemon.ToggleShortcut );

            // The style library has no problem, so its edit is saved; the settings wait for the shortcut.
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );
            Assert.Equal( "Pending palette", host.Store.Load( ).Value!.Palettes[0].Name );

            host.Click( ShortcutSettingsActions.ApplyName );
            await AboutWindowTests.Settle( );
            Assert.Equal( original, File.ReadAllBytes( host.Paths.Config ) );
            Assert.Equal( 0, desktop.Writes );
            Assert.Equal( "'<Super>g'", desktop.Binding );
            Assert.Equal( draft, field.Text );
            Assert.Contains( expected, host.Text( ShortcutSettingsActions.StatusName ) );

            host.Type( ShortcutField, "" );
            Assert.False( DataValidationErrors.GetHasErrors( field ) );
            host.Click( ShortcutSettingsActions.ApplyName );
            await PresetsTestHost.UntilAsync( ( ) => desktop.Writes > 0 );
            Assert.Null( new ConfigurationStore( host.Paths ).Load( ).Config.Daemon.ToggleShortcut );
            Assert.Equal( "'<Ctrl><Shift>g'", desktop.Binding );
        }, chinese: chinese );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ApplyCompletesLanguageAndPaletteSaveBeforeTouchingTheDesktop( )
    {
        var desktop = new FakeShortcutDesktop( );
        await RunShortcutWindow( desktop, async host =>
        {
            EditLanguageAndPalette( host );
            var titleAtWrite = "";
            var paletteAtWrite = "";
            var languageAtWrite = "";
            desktop.BeforeFirstWrite = ( ) =>
            {
                titleAtWrite = host.Window.Title;
                paletteAtWrite = host.Store.Load( ).Value!.Palettes[0].Name;
                languageAtWrite = new ConfigurationStore( host.Paths ).Load( ).Config.Ui.Language!;
            };

            host.Click( ShortcutSettingsActions.ApplyName );
            await PresetsTestHost.UntilAsync( ( ) => desktop.Writes > 0 || host.Text( EditorNames.SaveDetail ).Length > 0 );
            Assert.True( desktop.Writes > 0, host.Text( EditorNames.SaveDetail ) );
            Assert.Equal( SimplifiedChineseEditorTests.Text( ).Editor.WindowTitle, titleAtWrite );
            Assert.Equal( "Edited palette", paletteAtWrite );
            Assert.Equal( "zh-CN", languageAtWrite );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
            Assert.Equal( "<Super>g", host.Text( ShortcutSettingsActions.StatusName ) );
        } );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FailedConfigurationOrPaletteSaveLeavesTheDesktopAndAppliedLanguageAlone( bool stylesConflict )
    {
        var desktop = new FakeShortcutDesktop( );
        await RunShortcutWindow( desktop, async host =>
        {
            EditLanguageAndPalette( host );
            if ( stylesConflict )
            {
                Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "External palette" }] } ).Success );
            }
            else
            {
                File.AppendAllText( host.Paths.Config, "\n// external edit\n" );
            }

            host.Click( ShortcutSettingsActions.ApplyName );
            await host.UntilIdleAsync( ( ) => host.Text( EditorNames.SaveDetail ).Length > 0 );
            Assert.True( host.Styles.SaveConflict || host.Document.SaveConflict, host.Text( EditorNames.SaveDetail ) );
            Assert.Equal( 0, desktop.Writes );
            Assert.Equal( "'<Super>g'", desktop.Binding );
            Assert.Equal( ConfiguratorText.English.Editor.WindowTitle, host.Window.Title );
            Assert.NotEmpty( host.Text( EditorNames.SaveDetail ) );
        } );
    }

    /// <summary>Read and Apply sit side by side below the shortcut's note, each at its own width, rather than as two bars across the card.</summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReadAndApplySitSideBySideAtTheirOwnWidth( bool chinese )
    {
        await RunShortcutWindow( new FakeShortcutDesktop( ), host =>
        {
            var read = host.Find<Button>( ShortcutSettingsActions.ReadName );
            var apply = host.Find<Button>( ShortcutSettingsActions.ApplyName );

            Assert.Equal( read.Bounds.Top, apply.Bounds.Top );
            Assert.True( apply.Bounds.Left > read.Bounds.Right, $"Apply at {apply.Bounds} does not follow Read at {read.Bounds}." );
            Assert.Equal( read.DesiredSize.Width, read.Bounds.Width, WidthToleranceDips );
            Assert.Equal( apply.DesiredSize.Width, apply.Bounds.Width, WidthToleranceDips );

            return Task.CompletedTask;
        }, chinese );
    }

    private static void EditLanguageAndPalette( PresetsTestHost host )
    {
        EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
        host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited palette" );
        EditorTests.SelectSection( host.Window, UiLanguageNames.Section );
        host.Find<ComboBox>( "ui_language" ).SelectedIndex = ChineseLanguageIndex;
        EditorTests.SelectSection( host.Window, ToggleShortcut.Section );
        Assert.Equal( "zh-CN", host.Document.Config.Ui.Language );
        Assert.True( host.Styles.Dirty );
    }

    private static Task RunShortcutWindow( FakeShortcutDesktop desktop, Func<PresetsTestHost, Task> test, bool chinese = false ) =>
        PresetsTestHost.Run( test, PresetsTestHost.Seeded( ), section: ToggleShortcut.Section,
            initialConfig: new( ) { Daemon = new( ) { ToggleShortcut = "<Super>g" } },
            text: chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English,
            detectShortcut: _ => Task.FromResult( new ShortcutSetup( ShortcutBackend.Gnome, "/opt/wayscriber", desktop.Run ) ) );

    private sealed class FakeShortcutDesktop
    {
        private const string Schema = "org.gnome.settings-daemon.plugins.media-keys";

        private const string Entry = Schema + ".custom-keybinding:/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/wayscriber-toggle/";

        private readonly Dictionary<(string Schema, string Key), string> _values = new( )
        {
            [(Schema, "custom-keybindings")] = "['/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/wayscriber-toggle/']",
            [(Entry, "command")] = "'/opt/wayscriber --daemon-toggle'",
            [(Entry, "binding")] = "'<Super>g'"
        };

        internal string Binding => _values[(Entry, "binding")];

        internal int Writes { get; private set; }

        internal Action? BeforeFirstWrite { get; set; }

        internal Task<ProcessResult> Run( IReadOnlyList<string> arguments, CancellationToken stop )
        {
            if ( arguments[0] == "set" )
            {
                if ( Writes == 0 )
                {
                    BeforeFirstWrite?.Invoke( );
                }

                Writes++;
                _values[(arguments[1], arguments[2])] = arguments[3];
            }

            var reply = _values.GetValueOrDefault( (arguments[1], arguments[2]), "''" );

            return Task.FromResult( new ProcessResult( 0, Encoding.UTF8.GetBytes( reply ), "" ) );
        }
    }
}
