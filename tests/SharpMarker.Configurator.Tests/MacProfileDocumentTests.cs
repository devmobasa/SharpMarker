using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed class MacProfileDocumentTests
{
    [AvaloniaFact]
    public async Task MacSettingsKeepLinuxIntegrationActionsUnavailable( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-mac-settings-pages-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            var styles = new StyleLibraryDocument( new( paths.Styles ) );
            await document.LoadAsync( );
            await styles.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped, styles: styles, macPreview: true );
            var diagnosticReads = 0;
            window.DiagnosticsSource = _ =>
            {
                diagnosticReads++;

                return Task.FromResult<SharpMarker.Services.Diagnostics.DoctorReport?>( null );
            };

            window.Show( );
            try
            {
                window.Rebuild( );
                EditorTests.SelectSection( window, ConfiguratorSections.Background );
                window.UpdateLayout( );
                var messages = window
                    .GetVisualDescendants( )
                    .OfType<TextBlock>( );

                Assert.Contains( messages, text => text.Text == "This Linux integration is unavailable on macOS." );

                EditorTests.SelectSection( window, ConfiguratorSections.Diagnostics );
                window.UpdateLayout( );
                var diagnostics = window
                    .GetVisualDescendants( )
                    .OfType<Button>( );

                Assert.Contains( diagnostics, button => Equals( button.Content, "Create wayscriber command link" ) );

                window.RefreshSidebarStatus( );
                Assert.Equal( 0, diagnosticReads );

                EditorTests.SelectSection( window, ToggleShortcut.Section );
                window.UpdateLayout( );
                var buttons = window
                    .GetVisualDescendants( )
                    .OfType<Button>( );

                Assert.DoesNotContain( buttons, button => button.Name is ShortcutSettingsActions.ReadName or ShortcutSettingsActions.ApplyName );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task ConcurrentMacProfileEditsKeepDraftsUntilExplicitOverwriteOrDiscard( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-mac-settings-" );
        try
        {
            var launch = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse( ["--profile", root.FullName], null ) );
            var paths = launch.Paths;
            var document = new ConfigurationDocument( new( paths ) );
            var styles = new StyleLibraryDocument( new( paths.Styles ) );
            await document.LoadAsync( );
            await styles.LoadAsync( );
            document.Update( config => config with { Toolbar = config.Toolbar with { PositionY = 0.22f } } );
            styles.Update( library => RenamePreset( library, "Settings draft" ) );

            var other = new ConfigurationStore( paths );
            other.Load( );
            Assert.True( other.Save( new AppConfig { Toolbar = new( ) { PositionY = 0.33f } } ).Success );
            Assert.True( new StyleLibraryStore( paths.Styles ).Save( RenamePreset( StyleLibrary.BuiltIns, "Preview edit" ) ).Success );
            Assert.False( await document.SaveAsync( ) );
            Assert.False( await styles.SaveAsync( ) );
            Assert.True( document.SaveConflict );
            Assert.True( styles.SaveConflict );
            Assert.True( document.Dirty );
            Assert.True( styles.Dirty );
            Assert.Equal( 0.22f, document.Config.Toolbar.PositionY );
            Assert.Equal( "Settings draft", styles.Library.Presets[0].Name );

            Assert.True( await document.SaveAsync( overwrite: true ) );
            Assert.True( await styles.ReloadAsync( discard: true ) );
            Assert.Equal( 0.22f, new ConfigurationStore( paths ).Load( ).Config.Toolbar.PositionY );
            Assert.Equal( "Preview edit", styles.Library.Presets[0].Name );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static StyleLibrary RenamePreset( StyleLibrary library, string name ) =>
        library with { Presets = library.Presets.SetItem( 0, library.Presets[0] with { Name = name } ) };
}
