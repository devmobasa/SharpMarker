using System.Runtime.Versioning;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SimplifiedChineseEditorTests
{
    [AvaloniaFact]
    [SupportedOSPlatform( "linux" )]
    [Trait( "Category", "Linux" )]
    public async Task BackgroundResultsAreChineseAndKeepPathsAndExternalProcessDetail( )
    {
        using var tool = new StandInTool( """
            if [ -f "$0.fail" ]; then echo 'Keep Raw Detail' >&2; exit 7; fi
            printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'
            """ );
        var root = Directory.CreateTempSubdirectory( "sm-chinese-background-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var integration = Directory.CreateDirectory( Path.Combine( root.FullName, "integration" ) );
            File.WriteAllText( Path.Combine( integration.FullName, "wayscriber.desktop" ), IntegrationFiles.DesktopEntry( "/opt/Keep Name" ) );
            var setup = new IntegrationSetup( paths, root.FullName, tool.Path );
            var page = new BackgroundPage( Text( ), setup, false );
            var window = new Window { Content = page.View };
            window.Show( );
            try
            {
                await PresetsTestHost.UntilAsync( ( ) => AboutWindowTests.Find<Button>( window, "background_Status" ).IsEffectivelyEnabled );
                Assert.Contains( "桌面条目：未安装", BackgroundStatus( window ), StringComparison.Ordinal );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.InstallDesktopEntry ) ) );
                await PresetsTestHost.UntilAsync( ( ) => AboutWindowTests.Find<Button>( window, "background_Status" ).IsEffectivelyEnabled );
                Assert.Contains( "已安装：" + paths.DesktopEntry, BackgroundStatus( window ), StringComparison.Ordinal );
                Assert.Contains( "服务文件：未安装", BackgroundStatus( window ), StringComparison.Ordinal );
                Assert.Contains( "桌面条目：已安装", BackgroundStatus( window ), StringComparison.Ordinal );
                File.AppendAllText( paths.DesktopEntry, "Changed externally" );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.InstallDesktopEntry ) ) );
                await PresetsTestHost.UntilAsync( ( ) => AboutWindowTests.Find<Button>( window, "background_Status" ).IsEffectivelyEnabled );
                Assert.Contains( "已安装的文件发生变化；拒绝覆盖。备份已保留：", BackgroundStatus( window ), StringComparison.Ordinal );
                Assert.Contains( paths.DesktopEntry, BackgroundStatus( window ), StringComparison.Ordinal );
                File.WriteAllText( tool.Path + ".fail", "" );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "background_Status" ) );
                await PresetsTestHost.UntilAsync( ( ) => AboutWindowTests.Find<Button>( window, "background_Status" ).IsEffectivelyEnabled );
                Assert.Contains( "服务不可用：systemctl --user query 失败（7）：Keep Raw Detail", BackgroundStatus( window ), StringComparison.Ordinal );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static string BackgroundStatus( Window window ) => AboutWindowTests.Find<TextBlock>( window, "background_status" ).Text ?? "";
}
