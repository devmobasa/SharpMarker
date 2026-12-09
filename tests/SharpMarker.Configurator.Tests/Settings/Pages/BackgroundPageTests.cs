using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class BackgroundPageTests
{
    [AvaloniaFact]
    public void BackgroundSetupLinksToTheOverlayShortcutSettings( )
    {
        var opened = false;
        var page = new BackgroundPage( ConfiguratorText.English, openShortcuts: ( ) => opened = true );
        var button = AboutWindowTests.Find<Button>( page.View, BackgroundNames.OpenShortcuts );

        button.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );

        Assert.True( opened );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task KeyboardAndPointerActionsPublishAndUndoPrivateFilesAndReportFailures( bool ownerBound )
    {
        using var tool = new StandInTool( """
                                          printf '%s\n' "$*" >> "$0.calls"
                                          if [ -f "$0.fail" ]; then echo unavailable >&2; exit 1; fi
                                          if [ "$2" = show ]; then printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'; fi
                                          """ );

        var root = Directory.CreateTempSubdirectory( "sm-background-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var integration = Directory.CreateDirectory( System.IO.Path.Combine( root.FullName, "integration" ) ).FullName;

            File.WriteAllText( System.IO.Path.Combine( integration, "wayscriber.service" ), IntegrationFiles.Service( "/opt/wayscriber" ) );
            File.WriteAllText( System.IO.Path.Combine( integration, "wayscriber.desktop" ), IntegrationFiles.DesktopEntry( "/opt/wayscriber" ) );
            var page = new BackgroundPage( ConfiguratorText.English, new IntegrationSetup( paths, root.FullName, tool.Path ), ownerBound );
            var window = new Window { Width = 960, Height = 760, Content = new ScrollViewer { Content = page.View } };
            window.Show( );
            window.UpdateLayout( );
            try
            {
                await Until( ( ) => Status( window )
                    .Contains( "Service active: inactive", StringComparison.Ordinal ) );

                var remove = AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.RemoveService ) );
                Assert.Equal( !ownerBound, remove.IsEffectivelyEnabled );
                if ( ownerBound )
                {
                    Assert.Contains( "wayscriber --remove-service", ConfiguratorText.English.Settings.AttachedServiceRemoval );
                    Assert.False( File.Exists( paths.ServiceUnit ) );

                    return;
                }

                var refresh = AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.Status ) );
                Assert.True( refresh.Focus( NavigationMethod.Tab ) );
                window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
                window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
                await Until( ( ) => Status( window )
                    .Contains( "Service active: inactive", StringComparison.Ordinal ) );

                window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
                Assert.Equal( BackgroundNames.Action( SetupAction.InstallService ), (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );
                window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
                await Until( ( ) => Status( window )
                    .Contains( "enabled and started", StringComparison.Ordinal ) );

                Assert.Contains( "--user enable --now wayscriber.service", File.ReadAllLines( tool.Path + ".calls" ) );
                Click( window, BackgroundNames.Action( SetupAction.RemoveService ) );
                await Until( ( ) => Status( window )
                    .Contains( "Removed and restored", StringComparison.Ordinal ) );

                Assert.False( File.Exists( paths.ServiceUnit ) );
                Click( window, BackgroundNames.Action( SetupAction.InstallDesktopEntry ) );
                await Until( ( ) => File.Exists( paths.DesktopEntry ) &&
                                    AboutWindowTests.Find<Button>( window, BackgroundNames.Action( SetupAction.Status ) )
                                        .IsEffectivelyEnabled );

                Assert.Contains( "Exec=", File.ReadAllText( paths.DesktopEntry ) );
                Click( window, BackgroundNames.Action( SetupAction.RemoveDesktopEntry ) );
                await Until( ( ) => !File.Exists( paths.DesktopEntry ) &&
                                    Status( window )
                                        .Contains( "Removed and restored", StringComparison.Ordinal ) );

                File.WriteAllText( tool.Path + ".fail", "" );
                Click( window, BackgroundNames.Action( SetupAction.Status ) );
                await Until( ( ) => Status( window )
                    .Contains( "unavailable", StringComparison.Ordinal ) );

                Assert.True( refresh.IsEffectivelyEnabled );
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

    /// <summary>
    /// A package installs its own desktop entry and the bundle has no template: Settings reports that entry as present, before and after
    /// install, never as missing.
    /// </summary>
    [AvaloniaFact]
    public async Task APackagesDesktopEntryShowsAsPresentAndInstallPointsAtIt( )
    {
        using var tool = new StandInTool( """
                                          if [ "$2" = show ]; then printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'; fi
                                          """ );

        var root = Directory.CreateTempSubdirectory( "sm-background-ui-" );
        try
        {
            var data = System.IO.Path.Combine( root.FullName, "usr-share" );
            var packaged = System.IO.Path.Combine( data, "applications", "wayscriber.desktop" );
            Directory.CreateDirectory( System.IO.Path.GetDirectoryName( packaged )! );
            File.WriteAllText( packaged, IntegrationFiles.DesktopEntry( "/usr/bin/wayscriber" ) );
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName, [data] );
            var page = new BackgroundPage( ConfiguratorText.English, new IntegrationSetup( paths, root.FullName, tool.Path ), false );
            var window = new Window { Width = 960, Height = 760, Content = new ScrollViewer { Content = page.View } };

            window.Show( );
            window.UpdateLayout( );
            try
            {
                await Until( ( ) => Status( window )
                    .Contains( "Desktop entry: existing (not managed by setup)", StringComparison.Ordinal ) );

                Click( window, BackgroundNames.Action( SetupAction.InstallDesktopEntry ) );
                await Until( ( ) => Status( window )
                    .Contains( "Installed: " + packaged, StringComparison.Ordinal ) );

                Assert.Contains( "Desktop entry: existing (not managed by setup)", Status( window ), StringComparison.Ordinal );
                Assert.DoesNotContain( "Desktop entry: not installed", Status( window ), StringComparison.Ordinal );
                Assert.False( File.Exists( paths.DesktopEntry ) );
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

    private static string Status( Window window ) => AboutWindowTests.Find<TextBlock>( window, BackgroundNames.Status )
                                                         .Text ??
                                                     "";

    private static void Click( Window window, string name )
    {
        var button = AboutWindowTests.Find<Button>( window, name );
        button.BringIntoView( );
        window.UpdateLayout( );
        Dispatcher.UIThread.RunJobs( );
        var centre = button.TranslatePoint( new Point( button.Bounds.Width / 2, button.Bounds.Height / 2 ), window )!.Value;
        window.MouseDown( centre, MouseButton.Left );
        window.MouseUp( centre, MouseButton.Left );
    }

    private static async Task Until( Func<bool> condition )
    {
        for ( var attempt = 0; attempt < 500 && !condition( ); attempt++ )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( condition( ) );
    }
}
