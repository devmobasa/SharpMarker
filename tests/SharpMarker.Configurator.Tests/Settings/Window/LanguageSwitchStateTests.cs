using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class LanguageSwitchStateTests
{
    [AvaloniaFact]
    public async Task BoardDraftsKeepTheirIdentityAndUnpublishedNonTextEdits( )
    {
        await Run( "boards", async host =>
        {
            host.Click( BoardsNames.AddTemplate );
            host.Click( BoardsNames.AddTemplate );
            host.Click( BoardsNames.AddTemplate );
            BoardGalleryTestActions.Select( host.Window, "board-2" );
            host.Type( BoardsNames.Scope( 1 ) + BoardsNames.Name, "Second" );
            BoardGalleryTestActions.Select( host.Window, "board-3" );
            host.Type( BoardsNames.Scope( 2 ) + BoardsNames.Name, "Third" );
            BoardGalleryTestActions.Delete( host.Window, "board-1" );
            BoardGalleryTestActions.Select( host.Window, "board-2" );
            host.Type( BoardsNames.Scope( 1 ) + BoardsNames.Id, "invalid id" );
            host.Find<CheckBox>( BoardsNames.Scope( 1 ) + BoardsNames.Pinned ).IsChecked = true;
            await SwitchOverDrafts( host );
            Assert.Equal( "Second", host.Find<TextBox>( BoardsNames.Scope( 1 ) + BoardsNames.Name ).Text );
            Assert.Equal( "invalid id", host.Find<TextBox>( BoardsNames.Scope( 1 ) + BoardsNames.Id ).Text );
            Assert.True( host.Find<CheckBox>( BoardsNames.Scope( 1 ) + BoardsNames.Pinned ).IsChecked );
            BoardGalleryTestActions.Select( host.Window, "board-3" );
            Assert.Equal( "Third", host.Find<TextBox>( BoardsNames.Scope( 2 ) + BoardsNames.Name ).Text );
            Assert.Equal( ["Second", "Third"], host.Document.Config.Boards.Templates.Select( item => item.Name ) );
            Assert.False( host.Document.Dirty );
            host.Click( BoardsNames.AddTemplate );
            Assert.True( host.Exists( BoardsNames.Scope( 3 ) + BoardsNames.Name ) );
        } );
    }

    [AvaloniaFact]
    public async Task ThePeekDelayKeepsItsValueAndStillTakesEdits( )
    {
        await Run( "boards", async host =>
        {
            var name = FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.PeekDelayMs );
            host.Find<NumericUpDown>( name ).Value = 200;

            await SwitchOverDrafts( host );

            Assert.Equal( 200m, host.Find<NumericUpDown>( name ).Value );
            host.Find<NumericUpDown>( name ).Value = 300;
            Assert.Equal( 300, host.Document.Config.Boards.PeekDelayMs );
            host.Click( FieldNames.Reset( name ) );
            Assert.Equal( (150, 150m), (host.Document.Config.Boards.PeekDelayMs, host.Find<NumericUpDown>( name ).Value) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( SettingsCatalogNames.Drawing, "drawing_defaultThickness" )]
    [InlineData( "session", "session_path" )]
    [InlineData( SettingsCatalogNames.Drawing, "drawing_defaultColor" )]
    [InlineData( ConfiguratorSections.Overlay, "overlay_onboardingHints" )]
    [InlineData( ConfiguratorSections.Keybindings, "binding_edit_text_tool_pen" )]
    public async Task SwitchRestoresTheOwningEditorFocus( string section, string name )
    {
        await Run( section, async host =>
        {
            if ( section == ConfiguratorSections.Overlay )
            {
                EditorTests.OpenSetting( host.Window, section, "onboardingHints" );
            }

            if ( section == ConfiguratorSections.Keybindings )
            {
                name = KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen );
            }

            var field = host.Find<Control>( name );
            PageScroll.BringIntoView( field );
            var editor = field;
            if ( field is NumericUpDown )
            {
                editor = field.GetVisualDescendants( ).OfType<TextBox>( ).First( );
            }

            Assert.True( editor.Focus( ) );
            await Switch( host );
            var focused = Assert.IsAssignableFrom<Control>( host.Window.FocusManager!.GetFocusedElement( ) );
            var restored = host.Find<Control>( name );
            Assert.True( ReferenceEquals( restored, focused ) || focused.GetVisualAncestors( ).Contains( restored ), name );
            Assert.False( host.Document.Dirty );
        } );
    }

    [AvaloniaTheory]
    [InlineData( ( int ) KeybindingFilter.Modified )]
    [InlineData( ( int ) KeybindingFilter.Conflicts )]
    [InlineData( ( int ) KeybindingFilter.Unbound )]
    public async Task SwitchKeepsTheKeybindingFilterAndSearch( int value )
    {
        var filter = ( KeybindingFilter ) value;
        await Run( "keybindings", async host =>
        {
            host.Click( KeybindingNames.Filter( filter ) );
            host.Type( KeybindingNames.Search, "pen" );
            await AboutWindowTests.Settle( );
            await Switch( host );
            Assert.True( host.Find<ToggleButton>( KeybindingNames.Filter( filter ) ).IsChecked );
            Assert.Equal( "pen", host.Find<TextBox>( KeybindingNames.Search ).Text );
            var expected = new KeybindingEditor( host.Document.Config )
                .Query( filter, "pen", ConfiguratorTestText.Pseudo( ).Commands )
                .Select( entry => KeybindingNames.Of( KeybindingNames.Row, entry.Command.Id.Value ) );

            Assert.Equal( expected.Order( ), VisibleRows( host ).Order( ) );
            Assert.False( host.Document.Dirty );
        } );
    }

    [AvaloniaFact]
    public async Task SwitchKeepsFindByShortcut( )
    {
        await Run( "keybindings", async host =>
        {
            host.Click( KeybindingNames.Find );
            host.Window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );
            host.Window.KeyRelease( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );
            var before = VisibleRows( host );
            Assert.Single( before );
            await Switch( host );
            Assert.True( host.Showing( KeybindingNames.FindToken ) );
            Assert.Equal( before, VisibleRows( host ) );
            Assert.False( host.Document.Dirty );
        } );
    }

    private static string[] VisibleRows( PresetsTestHost host ) => host.Window
        .GetVisualDescendants( )
        .OfType<Control>( )
        .Where( control => control.IsEffectivelyVisible && control.Name?.StartsWith( KeybindingNames.Row, StringComparison.Ordinal ) == true )
        .Select( control => control.Name! )
        .ToArray( );

    private static Task Run( string section, Func<PresetsTestHost, Task> action ) => PresetsTestHost.Run( action,
        PresetsTestHost.Seeded( ), section: section, languages: ConfiguratorTestText.SwitchLanguages( ConfiguratorTestText.Pseudo( ) ) );

    /// <summary>A page's draft that cannot be written refuses a save of the settings, so the document is saved and the window switched directly.</summary>
    private static async Task SwitchOverDrafts( PresetsTestHost host )
    {
        Assert.True( await host.Document.SaveAsync( ) );
        host.Window.ApplyLanguage( ConfiguratorTestText.Pseudo( ) );
        await AboutWindowTests.Settle( );
    }

    private static async Task Switch( PresetsTestHost host )
    {
        host.Document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
        host.Click( EditorNames.Save );
        await PresetsTestHost.UntilAsync( ( ) => host.Window.Title == "[!! Wayscriber · Settings !!]" );
    }
}
