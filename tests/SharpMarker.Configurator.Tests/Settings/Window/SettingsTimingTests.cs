using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

/// <summary>Window creation through first headless render, and durable Save through the language rebuild.</summary>
public sealed class SettingsTimingTests( ITestOutputHelper output )
{
    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    [Trait( "Category", "Measurement" )]
    public async Task SettingsOpenAndSaveToSwitch( string language )
    {
        var root = Directory.CreateTempSubdirectory( "sm-language-measure-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var environment = new UiLanguageEnvironment( );
            var text = ConfiguratorLanguages.Shipped.Resolve( language, environment );
            for ( var index = 0; index < LocalNames.Samples; index++ )
            {
                document.Update( config => config with { Ui = new UiConfig { Language = language } } );
                Assert.True( await document.SaveAsync( ) );
                var start = Stopwatch.GetTimestamp( );
                var window = new EditorWindow( document, text, ConfiguratorLanguages.Shipped, section: "ui", languageEnvironment: environment );
                try
                {
                    window.Show( );
                    Render( window );
                    Report( language, "open", start );
                    var other = TestLanguages.Other( language );
                    await Switch( window, document, other );
                    await Switch( window, document, language );
                }
                finally
                {
                    window.Close( );
                }
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private async Task Switch( EditorWindow window, ConfigurationDocument document, string language )
    {
        var choice = AboutWindowTests.Find<ComboBox>( window, "ui_language" );
        choice.SelectedIndex = language == UiLanguageNames.English ? 1 : 2;
        var title = ConfiguratorLanguages.Shipped.Resolve( language, new( ) ).Editor.WindowTitle;
        var start = Stopwatch.GetTimestamp( );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
        await PresetsTestHost.UntilAsync( ( ) => IsSwitchReady( window, document, title ) );
        Render( window );
        Report( language, "save-to-switch", start );
        Assert.Equal( language, document.Config.Ui.Language );
        Assert.Equal( language == "en" ? "Interface" : "界面", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
    }

    private static bool IsSwitchReady( EditorWindow window, ConfigurationDocument document, string title ) =>
        !document.Dirty && window.Title == title && window.FocusManager?.GetFocusedElement( ) is Control { Name: "ui_language" };

    private static void Render( EditorWindow window )
    {
        window.UpdateLayout( );
        AvaloniaHeadlessPlatform.ForceRenderTimerTick( 1 );
        using var frame = window.CaptureRenderedFrame( );
        Assert.NotNull( frame );
    }

    private void Report( string language, string operation, long start )
    {
        var milliseconds = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        output.WriteLine( $"{language} {operation}: {milliseconds:F3} ms; advisory ceiling {LocalNames.CeilingMs} ms; " +
            $"within={milliseconds <= LocalNames.CeilingMs}" );
    }
}

file static class LocalNames
{
    internal const int Samples = 5;

    internal const double CeilingMs = 2000;
}
