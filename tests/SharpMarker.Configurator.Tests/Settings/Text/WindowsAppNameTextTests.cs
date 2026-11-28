using System.Reflection;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The Settings text that only the Windows app shows names it Wayscriber in each language, and never a preview; About names the
/// desktop it runs on.
/// </summary>
public sealed class WindowsAppNameTextTests
{
    [Fact]
    public void WindowsMessagesNameTheAppAndNeverAPreview( )
    {
        var english = ConfiguratorText.English;
        var chinese = (Diagnostics: new SimplifiedChineseDiagnosticsText( ), Editor: new SimplifiedChineseEditorText( ));
        string[] messages =
        [
            english.Diagnostics.WindowsPreviewUnavailable, english.Diagnostics.WindowsLogFolderUnavailable, english.Diagnostics.WindowsLoggingHelp,
            english.Editor.WindowsShortcutScope, english.Editor.WindowsSessionLocationHelp, chinese.Diagnostics.WindowsPreviewUnavailable,
            chinese.Diagnostics.WindowsLogFolderUnavailable, chinese.Diagnostics.WindowsLoggingHelp, chinese.Editor.WindowsShortcutScope,
            chinese.Editor.WindowsSessionLocationHelp
        ];

        Assert.All( messages, message =>
        {
            Assert.Contains( BuildInfo.ProductName, message, StringComparison.Ordinal );
            Assert.DoesNotContain( "preview", message, StringComparison.OrdinalIgnoreCase );
            Assert.DoesNotContain( "预览", message, StringComparison.Ordinal );
        } );
        Assert.Equal( "Open Settings from Wayscriber to see its diagnostics.", english.Diagnostics.WindowsPreviewUnavailable );
        Assert.Equal( "Canvas shortcuts need focus. Set Windows-wide shortcuts in the Wayscriber controls window.", english.Editor.WindowsShortcutScope );
        Assert.Equal( "请从 Wayscriber 打开设置，查看诊断信息。", chinese.Diagnostics.WindowsPreviewUnavailable );
    }

    [Fact]
    public void TheAboutTaglineNamesTheDesktopItRunsOn( )
    {
        CompanionText[] catalogues = [ConfiguratorText.English.Companion, new SimplifiedChineseCompanionText( )];

        Assert.All( catalogues, text =>
        {
            Assert.Contains( "Wayland", text.WaylandTagline, StringComparison.Ordinal );
            Assert.Contains( "Windows", text.WindowsTagline, StringComparison.Ordinal );
            Assert.Contains( "macOS", text.MacTagline, StringComparison.Ordinal );
            var running = OperatingSystem.IsWindows( ) ? text.WindowsTagline : OperatingSystem.IsMacOS( ) ? text.MacTagline : text.WaylandTagline;
            Assert.Equal( running, text.AboutTagline );
        } );
        Assert.Equal( "Screen annotation for Windows", ConfiguratorText.English.Companion.WindowsTagline );
        Assert.Equal( "macOS 屏幕标注", new SimplifiedChineseCompanionText( ).MacTagline );
    }

    [Fact]
    public void TheSettingsExecutableDescribesItselfAsWayscriberSettings( ) =>
        Assert.Equal( $"{BuildInfo.ProductName} Settings", typeof( ConfiguratorText ).Assembly.GetCustomAttribute<AssemblyTitleAttribute>( )?.Title );

    [Fact]
    public void TheUsageLineNamesSettingsByItsCommand( ) =>
        Assert.StartsWith( "Usage: wayscriber-configurator [--profile DIRECTORY", CompanionLaunch.Usage, StringComparison.Ordinal );
}
