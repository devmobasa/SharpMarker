using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class InterfaceLanguageTests
{
    [Theory]
    [InlineData( "zh_CN.UTF-8", "zh-CN" )]
    [InlineData( "zh_SG", "zh-CN" )]
    [InlineData( "zh-Hans", "zh-CN" )]
    [InlineData( "zh", "zh-CN" )]
    [InlineData( "zh_TW", "en" )]
    [InlineData( "zh_HK", "en" )]
    [InlineData( "de_DE", "en" )]
    [InlineData( "en_US", "en" )]
    [InlineData( "C", "en" )]
    public void ShippedRegistryResolvesTheDesktopLocaleAndHonoursTheOverride( string lang, string expected )
    {
        var names = new[] { "WAYSCRIBER_LANGUAGE", "LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG" };
        var original = names.ToDictionary( name => name, Environment.GetEnvironmentVariable );
        try
        {
            foreach ( var name in names )
            {
                Environment.SetEnvironmentVariable( name, null );
            }

            Environment.SetEnvironmentVariable( "LANG", lang );
            var selected = ApplicationLanguages.Shipped.Resolve( UiLanguageNames.Automatic );
            Assert.Equal( expected, selected.Resolution.Language );
            Assert.Equal( expected, selected.Text.Runtime.Language );
            if ( expected == UiLanguageNames.SimplifiedChinese )
            {
                ChineseCatalogueAssertions.AllAreasAreChinese( selected.Text );
            }

            Environment.SetEnvironmentVariable( "WAYSCRIBER_LANGUAGE", UiLanguageNames.English );
            Assert.Equal( "en", ApplicationLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese ).Text.Runtime.Language );
            Environment.SetEnvironmentVariable( "WAYSCRIBER_LANGUAGE", " ZH-Hans " );
            Assert.Equal( "zh-CN", ApplicationLanguages.Shipped.Resolve( UiLanguageNames.English ).Text.Runtime.Language );
            Assert.Equal( "zh-CN", RemoteCommands.ReplyLanguage( null ) );
            Assert.Equal( "en", RemoteCommands.ReplyLanguage( UiLanguageNames.English ) );
            Assert.Equal( expected, RemoteCommands.ReplyLanguage( UiLanguageNames.Automatic ) );

            Environment.SetEnvironmentVariable( "WAYSCRIBER_LANGUAGE", "auto" );
            Assert.Equal( expected, RemoteCommands.ReplyLanguage( null ) );
        }
        finally
        {
            foreach ( var pair in original )
            {
                Environment.SetEnvironmentVariable( pair.Key, pair.Value );
            }
        }
    }

    [Fact]
    public void ATraySnapshotChangesWithLanguageEvenWhenConfigurationComparesEqual( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        var text = ApplicationTestLanguages.Create( ).Resolve( UiLanguageNames.English ).Text.Tray;
        var before = model.Capture( s.App, shown: true, text );
        Assert.Same( before, model.Capture( s.App, shown: true, text ) );
        var config = s.App.State.Config;
        var selected = ApplicationTestLanguages.Create( ).Resolve( UiLanguageNames.SimplifiedChinese ).Text;
        s.App.ApplyConfiguration( config, selected.Runtime );
        Assert.Equal( config, s.App.State.Config );
        text = selected.Tray;
        var after = model.Capture( s.App, shown: true, text );
        Assert.NotSame( before, after );
        Assert.Contains( after.Items, item => item.Label == PseudoLocale.Expand( "Hide overlay" ) );
        Assert.Same( after, model.Capture( s.App, shown: true, text ) );
        Assert.StartsWith( "[!! Dråwing", after.Description, StringComparison.Ordinal );
        Assert.Equal( after.Description, after.Items[0].Label );
    }

}
