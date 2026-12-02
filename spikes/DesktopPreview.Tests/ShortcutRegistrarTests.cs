using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>A panel composed without a platform's shortcut registrar registers no global shortcut and says why.</summary>
public sealed class ShortcutRegistrarTests
{
    [AvaloniaFact]
    public async Task WithoutARegistrarTheDrawingShortcutIsUnavailableInThisBuild( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var panel = PanelTestFactory.Create( windowed: false, ( ) => { }, settingsPath: directory.File( "settings.json" ) );

        await panel.Shortcuts.InitializeShortcutAsync( readSaved: false );

        Assert.Contains( $"unavailable (global shortcuts are not available yet in {PreviewBuild.BuildName}).", panel.ShortcutStatus,
            StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( -9878 )]
    [InlineData( int.MinValue )]
    public void ASystemsOwnStatusStillNamesItsError( int status )
    {
        var error = PreviewShortcuts.ShortcutError( status );

        Assert.DoesNotContain( "not available yet", error, StringComparison.Ordinal );
        Assert.EndsWith( status.ToString( System.Globalization.CultureInfo.InvariantCulture ), error, StringComparison.Ordinal );
    }
}
