using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>What the Windows preview shows of the settings is decided without a window, and a reset keeps what it hides.</summary>
public sealed class WindowsPreviewSettingsTests
{
    [Fact]
    public void TheWindowsPreviewHidesTheIntegrationSectionsAndTheSettingsItDoesNotSupport( )
    {
        Assert.False( WindowsPreviewSettings.SectionSupported( ConfiguratorSections.Background ) );
        Assert.True( WindowsPreviewSettings.SettingSupported( "daemon", "updateCheck" ) );
        Assert.True( WindowsPreviewSettings.SettingSupported( "daemon", "updateFeedUrl" ) );
        Assert.False( WindowsPreviewSettings.SettingSupported( "daemon", "enabled" ) );
        Assert.False( WindowsPreviewSettings.SettingSupported( "daemon", "tray" ) );
        Assert.True( WindowsPreviewSettings.SettingSupported( SettingsCatalogNames.Capture, "filenameTemplate" ) );
        Assert.False( WindowsPreviewSettings.SettingSupported( SettingsCatalogNames.Capture, "regionReview" ) );
        Assert.True( WindowsPreviewSettings.SettingSupported( ConfiguratorSections.Overlay, SettingsCatalogNames.PreferredOutputKey ) );
        Assert.False( WindowsPreviewSettings.SettingSupported( ConfiguratorSections.Overlay, "multiMonitor" ) );
    }

    [Fact]
    public void AResetKeepsTheSettingsTheWindowsPreviewHides( )
    {
        var original = new AppConfig( ) with { Capture = new CaptureConfig( ) with { Enabled = false, RegionReview = false } };

        var reset = WindowsPreviewSettings.PreserveHiddenSettings( original, new AppConfig( ), [SettingsCatalogNames.Capture] );

        Assert.True( reset.Capture.Enabled );
        Assert.False( reset.Capture.RegionReview );
    }
}
