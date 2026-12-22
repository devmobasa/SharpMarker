using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The words people type that a setting's own texts do not use, each with the setting it must find first.</summary>
public sealed class SettingsSearchKeywordTests
{
    [Theory]
    [InlineData( "dark", "ui.theme" )]
    [InlineData( "animations", "ui.reducedMotion" )]
    [InlineData( "primary", "overlay.preferredOutput" )]
    [InlineData( "tutorial", "overlay.onboardingHints" )]
    [InlineData( "overlap", "overlay.controlsDodge" )]
    [InlineData( "bigger", "toolbar.scale" )]
    [InlineData( "inactive", "toolbar.idleFade" )]
    [InlineData( "keystrokes", "inputHud.enabled" )]
    [InlineData( "ripple", "clickHighlight.enabled" )]
    [InlineData( "paint", "drawing.defaultColor" )]
    [InlineData( "brush line", "drawing.defaultThickness" )]
    [InlineData( "stabilizer", "drawing.smoothingPasses" )]
    [InlineData( "location", "capture.screenshotDirectory" )]
    [InlineData( "jpeg", "capture.format" )]
    [InlineData( "magnifier", "capture.showRegionLoupe" )]
    [InlineData( "continue", "session.restoreOnStart" )]
    [InlineData( "zip", "session.compress" )]
    [InlineData( "autostart", "daemon.enabled" )]
    [InlineData( "notification area", "daemon.tray" )]
    [InlineData( "hotkey", "daemon.toggleShortcut" )]
    [InlineData( "upgrade", "daemon.updateCheck" )]
    [InlineData( "vsync", "performance.useFrameCallbacks" )]
    [InlineData( "jagged", "performance.enableAntialiasing" )]
    [InlineData( "verbose", "logging.minimumLevel" )]
    public void AnEverydayWordFindsItsSettingFirst( string query, string expected ) => AssertFirst( query, expected, ConfiguratorText.English );

    [Theory]
    [InlineData( "暗色", "ui.theme" )]
    [InlineData( "动效", "ui.reducedMotion" )]
    [InlineData( "主屏", "overlay.preferredOutput" )]
    [InlineData( "教程", "overlay.onboardingHints" )]
    [InlineData( "遮挡", "overlay.controlsDodge" )]
    [InlineData( "变大", "toolbar.scale" )]
    [InlineData( "闲置", "toolbar.idleFade" )]
    [InlineData( "击键", "inputHud.enabled" )]
    [InlineData( "点击效果", "clickHighlight.enabled" )]
    [InlineData( "涂色", "drawing.defaultColor" )]
    [InlineData( "线宽", "drawing.defaultThickness" )]
    [InlineData( "防抖", "drawing.smoothingPasses" )]
    [InlineData( "存放", "capture.screenshotDirectory" )]
    [InlineData( "图片类型", "capture.format" )]
    [InlineData( "放大镜", "capture.showRegionLoupe" )]
    [InlineData( "接着画", "session.restoreOnStart" )]
    [InlineData( "磁盘", "session.compress" )]
    [InlineData( "自启", "daemon.enabled" )]
    [InlineData( "通知区域", "daemon.tray" )]
    [InlineData( "全局", "daemon.toggleShortcut" )]
    [InlineData( "upgrade", "daemon.updateCheck" )]
    [InlineData( "垂直同步", "performance.useFrameCallbacks" )]
    [InlineData( "锯齿", "performance.enableAntialiasing" )]
    [InlineData( "详细", "logging.minimumLevel" )]
    [InlineData( "dark", "ui.theme" )]
    public void AnEverydayChineseWordFindsItsSettingFirst( string query, string expected ) =>
        AssertFirst( query, expected, ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) );

    private static void AssertFirst( string query, string expected, ConfiguratorText text )
    {
        var first = SettingsSearch
            .Find( new AppConfig( ), query, text )
            .SelectMany( group => group.Results )
            .FirstOrDefault( );

        Assert.Equal( (SearchKind.Setting, expected), (first?.Kind, $"{first?.Section}.{first?.Key}") );
    }
}
