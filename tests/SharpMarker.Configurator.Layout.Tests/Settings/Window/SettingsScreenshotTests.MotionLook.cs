using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( "interface", UiLanguageNames.English )]
    [InlineData( "interface", UiLanguageNames.SimplifiedChinese )]
    [InlineData( "profiles", UiLanguageNames.English )]
    [InlineData( "profiles", UiLanguageNames.SimplifiedChinese )]
    [InlineData( "print-overrides", UiLanguageNames.English )]
    [InlineData( "print-overrides", UiLanguageNames.SimplifiedChinese )]
    [InlineData( "frame-performance", UiLanguageNames.English )]
    [InlineData( "frame-performance", UiLanguageNames.SimplifiedChinese )]
    public async Task MotionAndLookCardsRenderAtBothScalesInBothLanguages( string state, string language )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
        await SettingsScreenshot.Render( "batch9-" + state + "-" + language, async ( window, document ) =>
        {
            window.Height = 1400;
            switch ( state )
            {
                case "interface":
                    document.Update( config => config with { Ui = config.Ui with { Accent = "#8844CC" } } );
                    window.Rebuild( );
                    EditorTests.SelectSection( window, "ui" );

                    break;
                case "profiles":
                    EditorTests.SelectSection( window, "renderProfiles" );

                    break;
                case "print-overrides":
                    EditorTests.SelectSection( window, "renderProfiles" );
                    AboutWindowTests.Click( AboutWindowTests.Find<Avalonia.Controls.Button>( window, "profile_duplicate_print" ) );
                    var target = AboutWindowTests.Find<ColorField>( window, "profile_0_0_to" );
                    SettingsWindowTests.Type( target.HexBox, "#123456" );
                    target.BringIntoView( );

                    break;
                case "frame-performance":
                    await ShowPerformance( window );

                    break;
            }
        }, text: text );
    }

    private static async Task ShowPerformance( EditorWindow window )
    {
        var buckets = ImmutableArray.CreateBuilder<FrameBucket>( );
        for ( var second = 0; second < 120; second++ )
        {
            var p95 = second % 15 + 1;
            buckets.Add( new( second, second % 60, p95, p95 + 2 ) );
        }

        var performance = new FramePerformance( buckets.ToImmutable( ), 1000d / 60, 184, 72 );
        window.DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( DiagnosticsSamples.Report( ) with { Performance = performance } );
        window.PerformanceSource = _ => Task.FromResult( performance );
        EditorTests.SelectSection( window, "diagnostics" );
        for ( var attempt = 0; attempt < 200 && !IsDiagnosticsLoaded( window ); attempt++ )
        {
            await AboutWindowTests.Settle( );
        }

        Assert.True( IsDiagnosticsLoaded( window ) );
    }
}
