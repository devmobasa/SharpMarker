using System.Runtime.CompilerServices;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class MonitorListGoldenTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task TheLiveListAndStandaloneMessageRenderInBothLanguagesAndScales( bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        var rows = new StringBuilder( );
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            document.Update( _ => MonitorDiscoveryCardTests.Settings );
            window.Height = 1550;
            window.Width = 1100;
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            window.MonitorSettings.Update( new( 1, true,
                [MonitorDiscoveryCardTests.Matched, MonitorDiscoveryCardTests.Joining, MonitorDiscoveryCardTests.LeftOut] ) );
            await AboutWindowTests.Settle( );
            CaptureText( rows, window.MonitorSettings.Card! );
            await ScreenshotScales.CaptureAll( window, "settings-monitors-live-" + text.Language );

            window.MonitorSettings.Update( null );
            await AboutWindowTests.Settle( );
            CaptureText( rows, window.MonitorSettings.Card! );
            await ScreenshotScales.CaptureAll( window, "settings-monitors-standalone-" + text.Language );
        } );

        Verify( rows.ToString( ), text.Language );
    }

    private static void CaptureText( StringBuilder rows, MonitorsCard card )
    {
        foreach ( var text in card.Rows.GetVisualDescendants( ).OfType<TextBlock>( ).Where( text => text.IsEffectivelyVisible ) )
        {
            rows.AppendLine( text.Text );
        }
    }

    private static void Verify( string actual, string language, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, language + ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, language + ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
