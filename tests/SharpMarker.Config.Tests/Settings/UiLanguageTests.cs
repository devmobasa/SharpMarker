using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class UiLanguageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "wayscriber-language-" ).FullName;

    [Theory]
    [InlineData( UiLanguageNames.Automatic, null, null, null, null, null, "en" )]
    [InlineData( UiLanguageNames.English, null, "zh", "zh", "zh", "zh", "en" )]
    [InlineData( UiLanguageNames.English, "zh_CN", null, null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, UiLanguageNames.English, "zh", null, null, null, "en" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, UiLanguageNames.Automatic, UiLanguageNames.English, null, null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "de:zh_CN.UTF-8", null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, "zh_TW:zh_HK:zh_MO:zh_Hant:zh_Hant_CN:zh_SG", null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, "zh-Hans-TW", null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, "zh-Hant-CN", UiLanguageNames.English, null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "  ZH_hAnS_HK.UTF-8@variant  ", null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, "zh", null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, "C:zh", "zh", null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "POSIX:zh", "zh", null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "en_GB:zh", "zh", null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "en_US.UTF-8@variant:zh", null, null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "de:fr", "zh_CN", UiLanguageNames.English, UiLanguageNames.English, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, null, "de", "zh-Hans", UiLanguageNames.English, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, null, null, "de", "zh_SG", "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, null, "C", "zh", "zh", "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "zh-Hant", "zh_TW", "zh_HK", "zh_MO", "en" )]
    [InlineData( UiLanguageNames.Automatic, null, "de", "fr", "es", "it", "en" )]
    [InlineData( "invalid", null, "zh", null, null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, "invalid", "zh", null, null, null, "zh-CN" )]
    [InlineData( " EN ", "  ", "zh", null, null, null, "en" )]
    [InlineData( UiLanguageNames.Automatic, "", "zh", null, null, null, "zh-CN" )]
    [InlineData( UiLanguageNames.Automatic, null, "eng:enm:zh", null, null, null, "zh-CN" )]
    public void ResolutionUsesExplicitInputsAndSupportedLocaleOrder( string setting, string? overridden, string? language,
        string? all, string? messages, string? lang, string expected )
    {
        var environment = new UiLanguageEnvironment( overridden, language, all, messages, lang );
        var result = UiLanguages.Resolve( setting, environment, [UiLanguageNames.English, UiLanguageNames.SimplifiedChinese] );
        Assert.Equal( expected, result.Language );
        Assert.Equal( overridden is "invalid", result.Diagnostic is not null );
    }

    [Theory]
    [InlineData( "auto", null, null, null, null, null, "zh-Hans-CN", "zh-CN" )]
    [InlineData( "auto", null, "de:fr", "de", "zh-Hant", "fr", "zh-Hans", "zh-CN" )]
    [InlineData( "auto", null, "en", null, null, null, "zh-Hans", "en" )]
    [InlineData( "auto", null, null, "C", null, null, "zh-Hans", "en" )]
    [InlineData( "auto", null, null, null, "en_GB", null, "zh-Hans", "en" )]
    [InlineData( "auto", null, null, null, null, "en_US.UTF-8", "zh-Hans", "en" )]
    [InlineData( "auto", "en", null, null, null, null, "zh-Hans", "en" )]
    [InlineData( "en", null, null, null, null, null, "zh-Hans", "en" )]
    [InlineData( "en", "auto", null, null, null, null, "zh-Hans", "zh-CN" )]
    [InlineData( "auto", "invalid", null, null, null, null, "zh-Hans", "zh-CN" )]
    [InlineData( "auto", null, null, null, null, null, "zh-Hant", "en" )]
    [InlineData( "auto", null, null, null, null, null, "", "en" )]
    public void AutomaticUsesThePlatformLanguageAfterPosix( string setting, string? overridden, string? language, string? all, string? messages,
        string? lang, string preferred, string expected )
    {
        var environment = new UiLanguageEnvironment( overridden, language, all, messages, lang, preferred );
        var result = UiLanguages.Resolve( setting, environment );

        Assert.Equal( expected, result.Language );
        Assert.Equal( overridden is "invalid", result.Diagnostic is not null );
    }

    [Fact]
    public void AutomaticRequiresThePlatformCatalogueToBeShipped( )
    {
        var environment = new UiLanguageEnvironment( PreferredApplicationLanguage: "zh-Hans" );

        Assert.Equal( "en", UiLanguages.Resolve( "auto", environment, ["en"] ).Language );
    }

    [Theory]
    [InlineData( UiLanguageNames.SimplifiedChinese, null, null )]
    [InlineData( UiLanguageNames.English, UiLanguageNames.SimplifiedChinese, null )]
    [InlineData( UiLanguageNames.Automatic, null, "zh_CN" )]
    public void TheCompleteChineseCatalogueShipsBesideEnglish( string setting, string? overridden, string? language )
    {
        Assert.Equal( "zh-CN", UiLanguages.Resolve( setting, new( overridden, language ) ).Language );
        Assert.Equal( ["en", "zh-CN"], UiLanguages.Shipped );
    }

    [Theory]
    [InlineData( UiLanguageNames.Automatic, "auto", false )]
    [InlineData( UiLanguageNames.English, "en", false )]
    [InlineData( "zh", "zh-CN", false )]
    [InlineData( "zh-Hans", "zh-CN", false )]
    [InlineData( "zh_CN", "zh-CN", false )]
    [InlineData( " ZH-cn ", "zh-CN", false )]
    [InlineData( "invalid", "en", true )]
    public void ConfigurationReadsAliasesReportsInvalidValuesAndWritesCanonicalValues( string authored, string expected, bool invalid )
    {
        var paths = new AppPaths( _root, _root, _root, _root );
        var store = new ConfigurationStore( paths );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"ui\":{\"language\":\"" + authored + "\"}}" );
        var loaded = store.Load( );
        Assert.Equal( expected, loaded.Config.Ui.Language );
        Assert.Equal( invalid, !loaded.Issues.IsEmpty );
        Assert.True( store.Save( loaded.Config ).Success );
        Assert.Equal( "{\"ui\":{\"language\":\"" + expected + "\"}}", File.ReadAllText( store.WritePath ) );
        Assert.Equal( expected, store.Load( ).Config.Ui.Language );
    }

    [Theory]
    [InlineData( "null" )]
    [InlineData( "42" )]
    [InlineData( "{}" )]
    [InlineData( "[]" )]
    public void InvalidLanguageTypesReportANormalIssueAndUseEnglishRatherThanAutomatic( string authored )
    {
        var store = new ConfigurationStore( new AppPaths( _root, _root, _root, _root ) );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"ui\":{\"language\":" + authored + "}}" );
        var loaded = store.Load( );
        Assert.Equal( "en", loaded.Config.Ui.Language );
        Assert.Contains( loaded.Issues, issue => issue.Key == "ui.language" );
    }

    public void Dispose( ) => Directory.Delete( _root, true );

    [Fact]
    public void TheWayscriberLanguageOverrideIsRead( )
    {
        var variables = new Dictionary<string, string?> { ["WAYSCRIBER_LANGUAGE"] = "zh-CN" };

        var environment = UiLanguageEnvironment.Read( name => variables.GetValueOrDefault( name ) );

        Assert.Equal( "zh-CN", environment.Override );
    }
}
