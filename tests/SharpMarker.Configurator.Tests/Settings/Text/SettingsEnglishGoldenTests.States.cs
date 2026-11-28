using System.Text;
using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    private static async Task AdditionalStates( StringBuilder rows )
    {
        await PresetsTestHost.Run( async host =>
        {
            Capture( rows, "Seeded presets", host.Window, host.Paths.StateDirectory );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "" );
            Capture( rows, "Invalid palette", host.Window, host.Paths.StateDirectory );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.English } } );
            Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Theirs" }] } ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );
            Capture( rows, "Partial save", host.Window, host.Paths.StateDirectory );
        }, PresetsTestHost.Seeded( ) );

        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            Directory.CreateDirectory( paths.Config );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 20 } } );

            // The window's own Save, which shows its result; saving the document directly would leave the window's status as it was.
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await PresetsTestHost.UntilAsync( ( ) => EditorTests.Sections( window ).IsEnabled && document.StatusInfo.Kind == DocumentStatusKind.SaveFailed );
            Capture( rows, "Failed save", window, paths.StateDirectory );
            Directory.Delete( paths.Config );
        } );

        await KeybindingsPageTests.Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            Capture( rows, "Shortcut text editor", host.Window, "" );
            var box = host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) );
            SettingsWindowTests.Type( box, "NotAKey" );
            Capture( rows, "Invalid shortcut text", host.Window, "" );
            SettingsWindowTests.Type( box, "Ctrl+K" );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );
            Capture( rows, "Shortcut conflict", host.Window, "" );
            await Task.CompletedTask;
        } );
    }
}
