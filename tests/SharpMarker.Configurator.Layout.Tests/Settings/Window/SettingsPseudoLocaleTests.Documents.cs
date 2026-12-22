using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public partial class SettingsPseudoLocaleTests
{
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task EverySaveFooterAndClosePromptUsesTheSelectedSnapshot( )
    {
        await WithWindow( async host =>
        {
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            Probe( host, "Unsaved" );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );
            Probe( host, "Saved" );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 19 } } );
            Assert.True( new ConfigurationStore( host.Paths ).Save( new AppConfig( ) ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Document.SaveConflict );
            Probe( host, "Save conflict" );
            host.Window.Close( );
            Probe( host, "Close prompt" );
        } );

        await WithWindow( async host =>
        {
            File.Delete( host.Paths.Config );
            Directory.CreateDirectory( host.Paths.Config );
            try
            {
                host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 20 } } );
                host.Click( EditorNames.Save );
                await host.UntilIdleAsync( ( ) => host.Document.StatusInfo.Kind == DocumentStatusKind.SaveFailed );
                Probe( host, "Failed save" );
            }
            finally
            {
                Directory.Delete( host.Paths.Config );
            }
        } );

        await WithWindow( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 21 } } );
            Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Theirs" }] } ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );
            Assert.False( host.Document.Dirty );
            Assert.True( host.Styles.Dirty );
            Probe( host, "Partial save" );
        } );
        await DocumentFailures( );
        Verify( );
    }

    private async Task DocumentFailures( )
    {
        foreach ( var raw in new[] { "{broken", "{\"schemaVersion\":999}", "{\"drawing\":{\"defaultThickness\":\"bad\"}}" } )
        {
            await WithWindow( async host =>
            {
                Directory.CreateDirectory( Path.GetDirectoryName( host.Paths.Config )! );
                File.WriteAllText( host.Paths.Config, raw );
                await host.Document.ReloadAsync( discard: true );
                host.Window.Rebuild( );
                Probe( host, "Configuration load " + raw );
                host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
                await host.Document.SaveAsync( );
                host.Window.Rebuild( );
                Probe( host, "Configuration save " + raw );
            } );
        }

        foreach ( var raw in new[] { "{broken", "{\"schemaVersion\":999}" } )
        {
            await WithWindow( async host =>
            {
                Probe( host, "Style library load " + raw );
                host.Styles.Update( StyleEdits.AddPalette );
                await host.Styles.SaveAsync( );
                host.Window.Rebuild( );
                Probe( host, "Style library save " + raw );
            }, rawStyles: raw );
        }
    }
}
