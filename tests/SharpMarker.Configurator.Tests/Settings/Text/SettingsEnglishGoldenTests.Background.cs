using System.Runtime.Versioning;
using System.Text;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    [SupportedOSPlatform( "linux" )]
    private static async Task ExtraBackground( StringBuilder rows )
    {
        using var tool = new StandInTool( """
            sleep 0.02
            if [ -f "$0.fail" ]; then echo unavailable >&2; exit 1; fi
            if [ "$2" = show ]; then printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'; fi
            """ );
        var root = Directory.CreateTempSubdirectory( "sm-background-golden-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var integration = Directory.CreateDirectory( Path.Combine( root.FullName, "integration" ) );
            File.WriteAllText( Path.Combine( integration.FullName, "wayscriber.service" ), IntegrationFiles.Service( "/opt/wayscriber" ) );
            File.WriteAllText( Path.Combine( integration.FullName, "wayscriber.desktop" ), IntegrationFiles.DesktopEntry( "/opt/wayscriber" ) );
            var setup = new IntegrationSetup( paths, root.FullName, tool.Path );
            var page = new BackgroundPage( setup: setup, ownerBound: false, text: ConfiguratorText.English );
            var window = new Window { Width = 960, Height = 760, Content = new ScrollViewer { Content = page.View } };
            window.Show( );
            try
            {
                await BackgroundReady( window );
                ExtraControl( rows, "Background initial state", page.View, root.FullName );
                foreach ( var action in new[] { SetupAction.InstallService, SetupAction.RemoveService, SetupAction.InstallDesktopEntry,
                             SetupAction.RemoveDesktopEntry, SetupAction.RemoveDesktopEntry } )
                {
                    ClickExtra( window, BackgroundNames.Action( action ) );
                    await BackgroundReady( window );
                    ExtraControl( rows, "Background " + action, page.View, root.FullName );
                }

                File.WriteAllText( tool.Path + ".fail", "" );
                ClickExtra( window, BackgroundNames.Action( SetupAction.Status ) );
                await BackgroundReady( window );
                ExtraControl( rows, "Background failure", page.View, root.FullName );
                foreach ( var state in new[] { "existing", "installed", "changed", "missing" } )
                {
                    SetDesktopState( paths, state );
                    rows.AppendLine( "Integration file state | " + setup.FileState( paths.DesktopEntry ) );
                }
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

    [SupportedOSPlatform( "linux" )]
    private static void SetDesktopState( AppPaths paths, string state )
    {
        var backup = paths.DesktopEntry + ".wayscriber-setup";
        Directory.CreateDirectory( Path.GetDirectoryName( paths.DesktopEntry )! );
        if ( state == "existing" )
        {
            File.WriteAllText( paths.DesktopEntry, "original" );
        }
        else if ( state == "installed" )
        {
            Directory.CreateDirectory( backup );
            File.WriteAllText( Path.Combine( backup, "installed" ), "original" );
        }
        else if ( state == "changed" )
        {
            File.WriteAllText( paths.DesktopEntry, "edited" );
        }
        else
        {
            File.Delete( paths.DesktopEntry );
        }
    }

    private static async Task BackgroundReady( Window window ) =>
        await PresetsTestHost.UntilAsync( ( ) => AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.Status ) ).IsEffectivelyEnabled );

    /// <summary>What the golden writes for a text that depends on the machine the test runs on.</summary>
    private const string HostText = "<host>";

    /// <summary>
    /// The settings window's Background page reads this machine's service status with systemctl when it shows, so what it says depends on
    /// the machine and on whether the read ended before the capture. The capture waits for the read and hands back what it shows, which the
    /// golden writes as <see cref="HostText"/>; <see cref="ExtraBackground"/> captures each status against a stand-in instead. Other
    /// sections have no such text.
    /// </summary>
    private static async Task<string?> HostServiceStatus( Window window, string section )
    {
        if ( section != PropertyNames.Background )
        {
            return null;
        }

        await PresetsTestHost.UntilAsync( ( ) => IsServiceStatusRead( window ) );

        return ServiceStatus( window ).Text;
    }

    /// <summary>Whether the page's read has shown its result: the actions are back and the status is neither the first one nor "Working…".</summary>
    private static bool IsServiceStatusRead( Window window )
    {
        var text = ConfiguratorText.English.Background;
        var status = ServiceStatus( window ).Text;

        return status != text.InitialStatus && status != text.Working &&
               AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.Status ) ).IsEffectivelyEnabled;
    }

    private static TextBlock ServiceStatus( Window window ) => AboutWindowTests.Find<TextBlock>( window, BackgroundNames.Status );
}
