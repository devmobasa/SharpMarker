using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    /// <summary>
    /// With everything saved the save bar asks for nothing, so Reload is a quiet button and nothing in the bar is primary; with
    /// unsaved edits Save is the bar's one primary action.
    /// </summary>
    [AvaloniaFact]
    public async Task TheSaveBarIsQuietAtRestAndSaveIsItsOnlyPrimaryActionWithEdits( )
    {
        await With( ( window, _, _ ) =>
        {
            var reload = AboutWindowTests.Find<Button>( window, EditorNames.Reload );
            Assert.True( reload.IsEffectivelyVisible );
            Assert.Same( CompanionTheme.Kit.GhostButton, reload.Theme );
            Assert.Empty( PrimaryBarButtons( window ) );

            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ).Value = 12;
            EndFrame( );

            Assert.Equal( [EditorNames.Save], PrimaryBarButtons( window ) );

            return Task.CompletedTask;
        } );
    }

    private static string[] PrimaryBarButtons( Window window ) =>
    [
        .. NoticeAndSaveBarButtons( window )
            .Where( button => ReferenceEquals( button.Theme, CompanionTheme.Kit.PrimaryButton ) )
            .Select( button => button.Name ?? "" )
    ];
}
