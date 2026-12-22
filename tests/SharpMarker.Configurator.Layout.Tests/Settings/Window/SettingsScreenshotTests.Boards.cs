using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( "boards-gallery", UiTheme.Dark )]
    [InlineData( "boards-gallery-builtin", UiTheme.Dark )]
    [InlineData( "boards-menu", UiTheme.Dark )]
    [InlineData( "boards-delete-confirm", UiTheme.Dark )]
    [InlineData( "boards-undo", UiTheme.Dark )]
    [InlineData( "boards-gallery-zh-CN", UiTheme.Dark )]
    [InlineData( "boards-gallery", UiTheme.Light )]
    [InlineData( "boards-gallery-builtin", UiTheme.Light )]
    [InlineData( "boards-menu", UiTheme.Light )]
    [InlineData( "boards-delete-confirm", UiTheme.Light )]
    [InlineData( "boards-undo", UiTheme.Light )]
    [InlineData( "boards-gallery-zh-CN", UiTheme.Light )]
    public async Task BoardGalleryStatesRenderAtBothScales( string state, UiTheme theme )
    {
        var text = state == "boards-gallery-zh-CN" ? ConfiguratorLanguage.Resolve( UiLanguageNames.SimplifiedChinese ) : ConfiguratorText.English;
        var name = theme == UiTheme.Light ? state + "-light" : state;
        await SettingsScreenshot.Render( name, async ( window, document ) =>
        {
            window.Width = 1200;
            window.Height = 1800;
            document.Update( config => config with
            {
                Ui = config.Ui with { Theme = theme },
                Boards = new( )
                {
                    Start = "notes",
                    Templates =
                    [
                        new( ) { Id = "notes", Name = "Lined notes", Color = "#203040", Paper = "lines", Spacing = 24 },
                        new( ) { Id = "planning", Name = "Planning", Color = "#fff0d0", Paper = "dots", Spacing = 24 }
                    ]
                }
            } );

            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            BoardGalleryTestActions.Select( window, state == "boards-gallery-builtin" ? "graph-paper" : "notes" );
            if ( state == "boards-menu" )
            {
                BoardGalleryTestActions.Menu( window, "notes" );
            }
            else if ( state == "boards-delete-confirm" )
            {
                BoardGalleryTestActions.Invoke( window, "notes", BoardsNames.Remove );
            }
            else if ( state == "boards-undo" )
            {
                BoardGalleryTestActions.Delete( window, "notes" );
            }

            await AboutWindowTests.Settle( );
        }, text: text );
    }
}
