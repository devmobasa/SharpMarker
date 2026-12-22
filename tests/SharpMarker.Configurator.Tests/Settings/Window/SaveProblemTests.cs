using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using static SharpMarker.Configurator.Tests.SettingsProfile;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// What stops a save is listed in the save bar, and each problem leads to its place in Settings. A problem in one file does not hold back
/// the unsaved edits of the other.
/// </summary>
public sealed class SaveProblemTests
{
    private const string UnusableKey = "Ctrl+Nope";

    private const string UnknownCommand = "future.command";

    private static readonly CommandId Pen = new( CommandIds.ToolPen );

    [AvaloniaFact]
    public async Task ShowMovesTheFocusToTheInvalidShortcut( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( ConfiguratorSections.Presets );
        profile.Document.Update( config => WithKeys( config, Pen, UnusableKey ) );
        window.Saving.Bar.Refresh( );

        // The search holds the pane, which Show leaves for the page.
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, EditorNames.SettingsSearch ), "marker" );
        await AboutWindowTests.Settle( );
        await ShowProblemAsync( window, 0 );

        AssertFocusWithin( window, KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) );
    }

    /// <summary>A command of a newer version has no row, so Show leads to the button that takes its entry out of the file.</summary>
    [AvaloniaFact]
    public async Task ShowMovesTheFocusToTheRemovalOfAnUnknownCommand( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( ConfiguratorSections.Presets );
        profile.Document.Update( config => WithKeys( config, new CommandId( UnknownCommand ), "Ctrl+Alt+9" ) );
        window.Rebuild( );
        await AboutWindowTests.Settle( );

        await ShowProblemAsync( window, 0 );
        AssertFocusWithin( window, KeybindingNames.Remove + UnknownCommand );
        await PressAsync( window, KeybindingNames.Remove + UnknownCommand );

        Assert.False( Shows( window, EditorNames.SaveProblems ) );
        Assert.True( window.Saving.CanSave( SaveScope.Both ) );
    }

    [AvaloniaFact]
    public async Task ShowMovesTheFocusToEachKindOfDraft( )
    {
        using var profile = new SettingsProfile( );
        profile.WriteOutside( config => config with
        {
            RenderProfiles = config.RenderProfiles with { Profiles = [new RenderProfileConfig { Id = "ocean", Name = "Ocean" }] },
            Boards = config.Boards with { Templates = [new BoardTemplateConfig { Id = "notes", Name = "Notes" }] }
        } );

        var window = await profile.OpenAsync( RenderProfileNames.Section );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_0_id" ), "print" );
        EditorTests.SelectSection( window, ConfiguratorSections.Boards );
        BoardGalleryTestActions.Select( window, "notes" );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 0, BoardsNames.Id ) ), "" );
        EditorTests.SelectSection( window, ToggleShortcut.Section );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, FieldNames.Of( ToggleShortcut.Section, ToggleShortcut.Key ) ), "Super+XF86Clear" );
        EditorTests.SelectSection( window, ConfiguratorSections.Presets );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ), "" );
        await AboutWindowTests.Settle( );

        var problems = window.Saving.Errors( SaveScope.Both );
        Assert.Equal( 4, problems.Length );

        foreach ( var (section, name) in new[]
                 {
                     (RenderProfileNames.Section, "profile_0_"),
                     (ConfiguratorSections.Boards, BoardsNames.Template( 0, BoardsNames.Card )),
                     (ToggleShortcut.Section, FieldNames.Of( ToggleShortcut.Section, ToggleShortcut.Key )),
                     (ConfiguratorSections.Presets, PresetsNames.PaletteName( 0, PresetsNames.CardPart ))
                 } )
        {
            await ShowProblemAsync( window, problems.IndexOf( problems.Single( problem => problem.Section == section ) ) );
            AssertFocusWithin( window, name );
        }
    }

    [AvaloniaFact]
    public async Task EachProblemHasARowThatOutlivesARefresh( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( ConfiguratorSections.Presets );
        profile.Document.Update( config => WithKeys( config, Pen, UnusableKey ) );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ), "" );
        await AboutWindowTests.Settle( );

        var second = AboutWindowTests.Find<Button>( window, NameParts.Numbered( EditorNames.ShowProblemPrefix, 1 ) );
        Assert.Equal( "Palette 1: Give it a name.", AutomationProperties.GetHelpText( second ) );
        Assert.True( second.Focus( ) );
        profile.EditThickness( profile.SavedThickness + 1 );
        window.Saving.Bar.Refresh( );

        Assert.True( second.IsFocused );
    }

    [AvaloniaFact]
    public async Task AnInvalidStyleDoesNotBlockASaveOfTheSettings( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( ConfiguratorSections.Presets );
        var thickness = profile.SavedThickness + 1;
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ), "" );
        await AboutWindowTests.Settle( );
        Assert.False( AboutWindowTests.Find<Button>( window, EditorNames.Save ).IsEnabled );

        profile.EditThickness( thickness );
        window.Saving.Bar.Refresh( );
        await PressAsync( window, EditorNames.Save );

        Assert.Equal( thickness, profile.SavedThickness );
        Assert.True( profile.Styles.Dirty );
        Assert.Equal( "Unsaved changes", Text( window, EditorNames.SaveState ) );
        Assert.Contains( "Saved config.json.", Text( window, EditorNames.SaveDetail ), StringComparison.Ordinal );
        Assert.True( Shows( window, EditorNames.SaveProblems ) );
        Assert.False( AboutWindowTests.Find<Button>( window, EditorNames.Save ).IsEnabled );
    }

    [AvaloniaFact]
    public async Task AnInvalidShortcutDoesNotBlockASaveOfTheStyles( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( ConfiguratorSections.Presets );
        profile.Document.Update( config => WithKeys( config, Pen, UnusableKey ) );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ), "Mine" );
        await AboutWindowTests.Settle( );

        await PressAsync( window, EditorNames.Save );

        Assert.False( profile.Styles.Dirty );
        Assert.True( profile.Document.Dirty );
        Assert.Contains( "Saved styles.json.", Text( window, EditorNames.SaveDetail ), StringComparison.Ordinal );
    }

    private static async Task ShowProblemAsync( EditorWindow window, int index )
    {
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, NameParts.Numbered( EditorNames.ShowProblemPrefix, index ) ) );
        await AboutWindowTests.Settle( );
    }

    private static void AssertFocusWithin( EditorWindow window, string name )
    {
        var focused = Assert.IsAssignableFrom<Control>( window.FocusManager!.GetFocusedElement( ) );

        Assert.Contains( focused.GetSelfAndVisualAncestors( ).OfType<Control>( ), control => control.Name == name );
    }

    private static AppConfig WithKeys( AppConfig config, CommandId command, string keys ) =>
        config with { Keybindings = config.Keybindings.SetItem( command, [keys] ) };
}
