using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Tests;

public sealed class WindowsEditorTests
{
    [AvaloniaFact]
    public async Task PreferredDisplayKeepsTheAliasUntilConfirmedAndRemembersTheDisconnectedTarget( )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-display-settings-" );
        try
        {
            await ExerciseDisplaySelectorAsync( AppPaths.ForProfile( directory.FullName ) );
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    private static async Task ExerciseDisplaySelectorAsync( AppPaths paths )
    {
        const string Output = @"\\.\DISPLAY2";
        var target = new string( 'A', 64 );
        var store = new ConfigurationStore( paths );
        Assert.True( store.Save( new AppConfig { Overlay = new( ) { PreferredOutput = Output } } ).Success );
        var document = new ConfigurationDocument( store );
        await document.LoadAsync( );
        var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped,
            ownerBound: true, section: ConfiguratorSections.Overlay, windowsPreview: true );
        window.Show( );
        try
        {
            var selector = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "preferredOutput" ) );
            var physical = new ConnectedOutput( 2, Output, "Studio display", null, null, null, 1, null, false )
            {
                WindowsIdentity = new( WindowsDisplayIdentityStatus.Identified, target, new( -1920, 0, 1920, 1080 ), false )
            };
            var mirror = new ConnectedOutput( 3, @"\\.\DISPLAY3", "Studio display", null, null, null, 1, null, false )
            {
                WindowsIdentity = new( WindowsDisplayIdentityStatus.Mirrored, null, new( 0, 0, 1920, 1080 ), true )
            };
            window.MonitorSettings.Update( new( MonitorDiscoveryProtocol.Version, true, [physical, mirror] ) );
            Assert.Equal( 4, selector.ItemCount );
            Assert.Contains( "legacy Windows name", SelectedDisplayCaption( selector ) );
            Assert.Equal( Output, document.Config.Overlay.PreferredOutput );
            Assert.False( document.Dirty );
            var mirrorItem = Assert.IsType<ComboBoxItem>( selector.Items[2] );
            Assert.False( mirrorItem.IsEnabled );
            Assert.Contains( "mirrored", mirrorItem.Content?.ToString( ) );

            selector.SelectedIndex = 1;
            var saved = document.Config.Overlay.PreferredOutput;
            Assert.True( WindowsDisplayPreference.TryParse( saved, out var preference ) );
            Assert.Equal( target, preference.TargetId );
            Assert.Contains( "-1920, 0", preference.Label );
            Assert.True( await document.SaveAsync( ) );

            window.MonitorSettings.Update( new( MonitorDiscoveryProtocol.Version, true, [mirror] ) );
            Assert.Contains( "Studio display", SelectedDisplayCaption( selector ) );
            Assert.Contains( "unavailable", SelectedDisplayCaption( selector ), StringComparison.OrdinalIgnoreCase );
            Assert.Equal( saved, document.Config.Overlay.PreferredOutput );
            Assert.False( document.Dirty );

            window.MonitorSettings.Update( new( MonitorDiscoveryProtocol.Version, true, [physical with { Name = @"\\.\DISPLAY7" }] ) );
            Assert.Contains( "DISPLAY7", SelectedDisplayCaption( selector ) );
            Assert.Equal( saved, document.Config.Overlay.PreferredOutput );
            Assert.False( document.Dirty );
        }
        finally
        {
            window.Close( );
        }
    }

    private static string SelectedDisplayCaption( ComboBox selector ) =>
        Assert.IsType<string>( Assert.IsType<ComboBoxItem>( selector.SelectedItem ).Content );

    [AvaloniaFact]
    public async Task DiagnosticsShowsTheReportFromTheOwnerPipe( )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-preview-report-" );
        try
        {
            var document = new ConfigurationDocument( new( AppPaths.ForProfile( directory.FullName ) ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped,
                ownerBound: true, section: ConfiguratorSections.Diagnostics, windowsPreview: true );
            window.Show( );
            try
            {
                var report = AboutWindowTests.Find<SelectableTextBlock>( window, "windows_preview_report" );
                var copy = AboutWindowTests.Find<Button>( window, DiagnosticsNames.CopyDebugInfo );
                Assert.False( copy.IsEnabled );

                const string Summary = "Rendering backend: OpenGL\nLast composed frame: compose 2 ms";
                var payload = MonitorDiscoveryProtocol.Write( new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [] )
                {
                    WindowsPreviewReport = Summary
                } );
                window.MonitorSettings.Update( MonitorDiscoveryProtocol.Read( payload ) );

                Assert.Equal( Summary, report.Text );
                Assert.True( copy.IsEnabled );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    /// <summary>
    /// Settings takes the live lease of a session file for its owner's only while the newest report on the owner pipe names that file, read as
    /// each save starts: a report that comes after the window opened counts, and once the preview withdraws it the file is checked again.
    /// </summary>
    [AvaloniaFact]
    public async Task EachSaveTrustsOnlyTheNewestReportOfTheSessionFileThePreviewHolds( )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-session-report-" );
        try
        {
            var paths = AppPaths.ForProfile( directory.FullName );
            var store = new ConfigurationStore( paths );
            var document = new ConfigurationDocument( store );
            await document.LoadAsync( );
            var started = WindowsSessionPath.Resolve( paths, null );
            var working = Path.Combine( directory.FullName, "Working.wayscriber" );
            var checks = new List<(string Path, bool LiveLease)>( );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped, ownerBound: true,
                section: SettingNames.Session, field: new( SettingNames.Session, "path" ), windowsPreview: true,
                requireSessionAvailable: ( path, liveLease ) =>
                {
                    checks.Add( (path, liveLease) );
                    if ( liveLease && SessionStore.PathComparer.Equals( path, started ) )
                    {
                        throw new IOException( "The session file is busy." );
                    }
                } );
            window.Show( );
            try
            {
                var box = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingNames.Session, "path" ) );
                var save = AboutWindowTests.Find<Button>( window, EditorNames.Save );
                var status = AboutWindowTests.Find<TextBlock>( window, EditorNames.SaveDetail );
                async Task SaveAsync( string typed, Func<bool> done )
                {
                    SettingsWindowTests.Type( box, typed );
                    AboutWindowTests.Click( save );
                    await PathAndSliderControlsTests.WaitForAsync( done );
                }

                await SaveAsync( working, ( ) => document.SavedConfig.Session.Path is not null && !document.Dirty );
                window.MonitorSettings.Update( HeldReport( started ) );
                await SaveAsync( "", ( ) => document.SavedConfig.Session.Path is null && !document.Dirty );
                await SaveAsync( working, ( ) => document.SavedConfig.Session.Path is not null && !document.Dirty );
                window.MonitorSettings.Update( HeldReport( null ) );
                await SaveAsync( "", ( ) => status.Text?.Contains( "busy", StringComparison.OrdinalIgnoreCase ) == true );

                Assert.Equal( working, store.Load( ).Config.Session.Path );
                var chosen = WindowsSessionPath.Resolve( paths, working );
                Assert.Equal( new[] { (chosen, true), (started, false), (chosen, true), (started, true) }, checks );
            }
            finally
            {
                await window.DrainSaveForOwnerExitAsync( );
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    /// <summary>A snapshot from the owner pipe that names the session file the preview holds, or none, as Settings reads it.</summary>
    internal static MonitorDiscovery HeldReport( string? held ) => MonitorDiscoveryProtocol.Read( MonitorDiscoveryProtocol.Write(
        new MonitorDiscovery( MonitorDiscoveryProtocol.Version, true, [] ) { WindowsHeldSession = held } ) )!;

    [AvaloniaFact]
    public async Task WindowsHidesUnsupportedIntegrationSearchResultsAndKeepsDrawingSettings( )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-editor-settings-" );
        try
        {
            var document = new ConfigurationDocument( new( AppPaths.ForProfile( directory.FullName ) ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped,
                section: ConfiguratorSections.Background, windowsPreview: true );
            window.Show( );
            try
            {
                Assert.DoesNotContain( window.SearchIndex, item => item.Section == ConfiguratorSections.Background );
                Assert.Equal( new[] { "updateCheck", "updateCheckHours", "updateFeedUrl", "updateIncludePreReleases", "updateNotify" },
                    window.SearchIndex.Where( item => item.Section == "daemon" && item.Kind == SearchKind.Setting )
                        .Select( item => item.Key ).Order( StringComparer.Ordinal ) );
                Assert.Equal( SearchKind.Section, Assert.Single( window.SearchIndex, item => item.Section == ConfiguratorSections.Diagnostics ).Kind );
                Assert.Equal( new[] { "copyToClipboard", "enabled", "exitAfterCapture", "filenameTemplate", "ocrLanguages", "pdfFilenameTemplate",
                        "screenshotDirectory" },
                    window.SearchIndex.Where( item => item.Section == "capture" && item.Kind == SearchKind.Setting )
                        .Select( item => item.Key ).Order( StringComparer.Ordinal ) );
                Assert.Contains( window.SearchIndex, item => item.Section == ConfiguratorSections.Session && item.Key == "restoreOnStart" );
                Assert.Contains( window.SearchIndex, item => item.Section == ConfiguratorSections.Session && item.Key == "path" );
                Assert.Contains( window.SearchIndex, item => item.Section == SettingsCatalogNames.Logging && item.Key == "fileEnabled" );
                Assert.Contains( window.SearchIndex, item => item.Section == SettingsCatalogNames.Logging && item.Key == "minimumLevel" );
                Assert.DoesNotContain( window.SearchIndex, item => item.Kind == SearchKind.Setting &&
                    ConfiguratorSettings.IsMonitorsCard( item.Section, item.Key ) );
                Assert.DoesNotContain( window.SearchIndex, item => item.Section == ConfiguratorSections.Overlay &&
                    item.Key is "multiMonitor" or "useSeveralMonitors" or "pagePerMonitor" );
                Assert.Contains( window.SearchIndex, item => item.Section == "toolbar" && item.Key == "scale" );
                Assert.Contains( window.SearchIndex, item => item.Section == "performance" && item.Key == "enableAntialiasing" );
                Assert.DoesNotContain( window.SearchIndex, item => item.Section == "performance" && item.Kind == SearchKind.Setting &&
                    item.Key != "enableAntialiasing" );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }
}
