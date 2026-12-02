using Avalonia.Headless.XUnit;
using Avalonia.Input;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ShortcutPreferenceTests
{
    [AvaloniaFact]
    public async Task RebindingPersistsTheChoiceAndConflictsKeepThePreviousRegistration( )
    {
        RequireMac( );
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "settings.json" );
        using var panel = PanelTestFactory.Create( windowed: false, ( ) => { }, settingsPath: path, shortcutRegister: MacDrawingShortcut.TryRegister );
        var chosen = new PreviewShortcut( Key.J, KeyModifiers.Meta | KeyModifiers.Alt );
        var taken = new PreviewShortcut( Key.K, KeyModifiers.Control | KeyModifiers.Alt );
        try
        {
            await panel.Shortcuts.InitializeShortcutAsync( );
            Assert.True( await panel.Shortcuts.ApplyShortcutAsync( chosen ) );
            Assert.Equal( chosen, PreviewFileIO.LoadShortcut( path ) );
            Assert.Equal( chosen, panel.Shortcuts.DrawingShortcut );
            using var reservation = MacDrawingShortcut.TryRegister( taken, ( ) => { }, out var status );
            Assert.Equal( 0, status );
            Assert.NotNull( reservation );
            Assert.False( await panel.Shortcuts.ApplyShortcutAsync( taken ) );
            Assert.Equal( chosen, panel.Shortcuts.DrawingShortcut );
            Assert.Equal( chosen, PreviewFileIO.LoadShortcut( path ) );
            using var duplicate = MacDrawingShortcut.TryRegister( chosen, ( ) => { }, out status );
            Assert.NotEqual( 0, status );
            Assert.Null( duplicate );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }

        using var reopened = PanelTestFactory.Create( windowed: false, ( ) => { }, settingsPath: path, shortcutRegister: MacDrawingShortcut.TryRegister );
        await reopened.Shortcuts.InitializeShortcutAsync( );
        Assert.Equal( chosen, reopened.Shortcuts.DrawingShortcut );
    }

    [AvaloniaFact]
    public async Task SettingsPublicationFailureKeepsTheOldShortcutAndReleasesTheCandidate( )
    {
        RequireMac( );
        using var directory = new PreviewTemporaryDirectory( );
        using var panel = PanelTestFactory.Create( windowed: false, ( ) => { }, settingsPath: directory.Root,
            shortcutRegister: MacDrawingShortcut.TryRegister );

        try
        {
            await panel.Shortcuts.InitializeShortcutAsync( );
            var chosen = new PreviewShortcut( Key.J, KeyModifiers.Meta | KeyModifiers.Alt );
            Assert.False( await panel.Shortcuts.ApplyShortcutAsync( chosen ) );
            Assert.Equal( PreviewShortcut.Default, panel.Shortcuts.DrawingShortcut );
            using var candidate = MacDrawingShortcut.TryRegister( chosen, ( ) => { }, out var status );
            Assert.Equal( 0, status );
            Assert.NotNull( candidate );
            using var previous = MacDrawingShortcut.TryRegister( PreviewShortcut.Default, ( ) => { }, out status );
            Assert.NotEqual( 0, status );
            Assert.Null( previous );
            Assert.Empty( Directory.GetFiles( directory.Root ) );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task ApplyingTheActiveDefaultRepairsInvalidSettingsWithoutReleasingIt( )
    {
        RequireMac( );
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "settings.json" );
        File.WriteAllText( path, "null" );
        using var panel = PanelTestFactory.Create( windowed: false, ( ) => { }, settingsPath: path, shortcutRegister: MacDrawingShortcut.TryRegister );
        await panel.Shortcuts.InitializeShortcutAsync( );
        Assert.Equal( "null", File.ReadAllText( path ) );
        Assert.True( await panel.Shortcuts.ApplyShortcutAsync( PreviewShortcut.Default ) );
        Assert.Equal( PreviewShortcut.Default, PreviewFileIO.LoadShortcut( path ) );
        using var duplicate = MacDrawingShortcut.TryRegister( ( ) => { }, out var status );
        Assert.NotEqual( 0, status );
        Assert.Null( duplicate );
    }

    private static void RequireMac( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "Requires native macOS hotkey registration." );
        }
    }
}
