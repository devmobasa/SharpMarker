using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ShortcutSettingsActionsTests
{
    private const string DebounceField = "daemon_activationDebounceMs";

    private const int DefaultDebounceMs = 250;

    private const int EditedDebounceMs = 300;

    /// <summary>
    /// A save that failed and whose edit was then undone by hand leaves nothing to save, so Apply's save is complete and Apply goes ahead.
    /// The window once remembered the failed save until a reload, and Apply stopped without a word.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ApplyGoesAheadAfterAFailedSaveWhoseEditWasUndoneByHand( )
    {
        var desktop = new FakeShortcutDesktop( );
        await RunShortcutWindow( desktop, async host =>
        {
            host.Type( ShortcutField, "Ctrl+Alt+X" );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );

            File.AppendAllText( host.Paths.Config, " " );
            var debounce = host.Find<NumericUpDown>( DebounceField );
            debounce.Value = EditedDebounceMs;
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Document.SaveConflict );
            debounce.Value = DefaultDebounceMs;
            Assert.False( host.Document.Dirty );

            host.Click( ShortcutSettingsActions.ApplyName );
            await PresetsTestHost.UntilAsync( ( ) => desktop.Writes > 0 );

            Assert.Equal( "'<Ctrl><Alt>x'", desktop.Binding );
        } );
    }
}
