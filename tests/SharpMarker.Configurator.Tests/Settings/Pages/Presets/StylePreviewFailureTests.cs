using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

public sealed class StylePreviewFailureTests
{
    [AvaloniaFact]
    public async Task AFontFailureStaysInTheCardAndALaterRefreshCanRecover( )
    {
        using var renderer = new StylePreviewRenderer( );
        var fail = true;
        StylePreviewRenderer GetRenderer( )
        {
            if ( fail )
            {
                throw new InvalidOperationException( "font unavailable" );
            }

            return renderer;
        }

        using var card = new StylePreviewCard( ConfiguratorText.English, ( ) => new AppConfig( ), GetRenderer,
            StylePreviewBackground.Both, _ => { } );
        var window = new Window { Width = 900, Height = 450, Content = card.View };
        window.Show( );
        try
        {
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            var help = AboutWindowTests.Find<TextBlock>( window, StylePreviewNames.Help );
            Assert.Equal( "The preview could not be drawn: font unavailable", help.Text );
            Assert.True( window.IsEnabled );
            fail = false;
            card.Refresh( );
            await AboutWindowTests.Settle( );
            Assert.Equal( ConfiguratorText.English.Previews.Help, help.Text );
            Assert.NotNull( AboutWindowTests.Find<StylePreviewImage>( window, StylePreviewNames.Image( StylePreviewBoard.Whiteboard ) ).Source );
        }
        finally
        {
            window.Close( );
        }
    }
}
