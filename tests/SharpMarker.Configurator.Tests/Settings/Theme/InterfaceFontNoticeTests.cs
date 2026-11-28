using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class InterfaceFontNoticeTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SettingsReportsMissingFontsInEnglishOnceWithoutBlockingEdits( bool coversHan )
    {
        var probes = new List<int>( );
        await PresetsTestHost.Run( host =>
        {
            Assert.Empty( probes );
            var chinese = ConfiguratorText.English with { Language = UiLanguageNames.SimplifiedChinese };
            host.Window.ApplyLanguage( chinese );
            host.Window.UpdateLayout( );
            Assert.NotEmpty( probes );
            var notice = host.Find<Avalonia.Controls.TextBlock>( EditorNames.SaveNotice );
            Assert.Equal( !coversHan, notice.IsEffectivelyVisible );
            if ( !coversHan )
            {
                Assert.Contains( "Simplified Chinese (简体中文)", notice.Text! );
                Assert.Contains( "Arch: noto-fonts-cjk", notice.Text! );
                Assert.Contains( "Debian/Ubuntu: fonts-noto-cjk", notice.Text! );
                Assert.Contains( "Fedora: google-noto-sans-cjk-fonts", notice.Text! );
            }

            host.Type( EditorNames.SettingsSearch, "font" );
            Assert.NotEmpty( host.Find<Avalonia.Controls.TextBox>( EditorNames.SettingsSearch ).Text! );
            var count = probes.Count;
            host.Window.ApplyLanguage( ConfiguratorText.English );
            host.Window.ApplyLanguage( chinese );
            host.Window.UpdateLayout( );
            Assert.Equal( count, probes.Count );
            Assert.False( notice.IsEffectivelyVisible );

            return Task.CompletedTask;
        }, containsInterfaceGlyph: scalar =>
        {
            probes.Add( scalar );

            return coversHan;
        } );
    }
}
