using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using SharpMarker.TestSupport;
using static SharpMarker.Configurator.Tests.SelectedTextAssertions;

namespace SharpMarker.Configurator.Tests;

[Trait( "Category", "Linux" )]
public sealed class BackgroundLanguageTests
{
    private const double CaptionToleranceDips = 0.5;

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    [SupportedOSPlatform( "linux" )]
    public async Task BackgroundActionsFileStatesAndFailuresUseSelectedText( bool ownerBound )
    {
        using var tool = new StandInTool( """
            sleep 0.02
            if [ -f "$0.fail" ]; then echo unavailable >&2; exit 1; fi
            if [ "$2" = show ]; then
                if [ -f "$0.state" ]; then cat "$0.state"; else printf 'LoadState=not-found\nUnitFileState=\nActiveState=inactive\n'; fi
            fi
            """ );
        var root = Directory.CreateTempSubdirectory( "sm-background-language-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var integration = Directory.CreateDirectory( Path.Combine( root.FullName, "integration" ) );
            File.WriteAllText( Path.Combine( integration.FullName, "wayscriber.service" ), IntegrationFiles.Service( "/opt/wayscriber" ) );
            File.WriteAllText( Path.Combine( integration.FullName, "wayscriber.desktop" ), IntegrationFiles.DesktopEntry( "/opt/wayscriber" ) );
            var text = ConfiguratorTestText.Pseudo( );
            var setup = new IntegrationSetup( paths, root.FullName, tool.Path );
            var page = new BackgroundPage( text, setup, ownerBound );
            var window = new Window { Width = 960, Height = 760, Content = new ScrollViewer { Content = page.View } };
            window.Show( );
            try
            {
                await Ready( window );
                Assert.All( Labels( page.View ), Selected );
                window.Width = 424;
                window.Height = 440;
                window.UpdateLayout( );
                var scroll = Assert.IsType<ScrollViewer>( window.Content );
                PageScroll.ScrollTo( scroll, new Vector( 0, scroll.Extent.Height ) );
                await ScreenshotScales.CaptureAll( window, "rest-background-pseudo-minimum" );
                AssertCompleteButtonCaption( window, text.Background.RemoveDesktop );
                window.Width = 960;
                window.Height = 760;
                Assert.Equal( !ownerBound, AboutWindowTests.Find<Button>( window, "background_RemoveService" ).IsEnabled );
                var actions = new[] { SetupAction.InstallService, SetupAction.RemoveService, SetupAction.InstallDesktopEntry,
                    SetupAction.RemoveDesktopEntry, SetupAction.RemoveDesktopEntry };
                foreach ( var action in actions.Where( action => !ownerBound || action != SetupAction.RemoveService ) )
                {
                    AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, BackgroundNames.Action( action ) ) );
                    Assert.Equal( "[!! Working… !!]", Status( window ) );
                    await Ready( window );
                    Assert.All( Labels( page.View ), Selected );
                }

                foreach ( var state in Enum.GetValues<SetupFileState>( ) )
                {
                    SetFileState( paths.DesktopEntry, state );
                    await Refresh( window );
                    Assert.Contains( text.Background.FileStates[state], Status( window ), StringComparison.Ordinal );
                    Assert.All( Labels( page.View ), Selected );
                }

                foreach ( var state in new[] { "enabled", "disabled", "static", "masked", "enabled-runtime" } )
                {
                    File.WriteAllText( tool.Path + ".state", "LoadState=loaded\nUnitFileState=" + state + "\nActiveState=active\n" );
                    await Refresh( window );
                    Assert.Contains( text.Background.ServiceStates[state], Status( window ), StringComparison.Ordinal );
                }

                File.WriteAllText( tool.Path + ".fail", "" );
                await Refresh( window );
                Assert.Contains( "[!! systemctl --user query failed", Status( window ), StringComparison.Ordinal );
                Assert.All( Labels( page.View ), Selected );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "background_InstallDesktopEntry" ) );
                await Ready( window );
                Assert.Contains( "[!! The installed file changed;", Status( window ), StringComparison.Ordinal );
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

    private static void SetFileState( string target, SetupFileState state )
    {
        var backup = target + ".wayscriber-setup";
        Directory.CreateDirectory( Path.GetDirectoryName( target )! );
        File.Delete( target );
        if ( Directory.Exists( backup ) )
        {
            Directory.Delete( backup, true );
        }

        if ( state is SetupFileState.Installed or SetupFileState.Changed or SetupFileState.UndoPending )
        {
            Directory.CreateDirectory( backup );
            File.WriteAllText( Path.Combine( backup, "installed" ), "original" );
        }

        if ( state is SetupFileState.Installed or SetupFileState.Changed or SetupFileState.Unmanaged )
        {
            File.WriteAllText( target, state == SetupFileState.Changed ? "edited" : "original" );
        }
    }

    private static string Status( Window window ) => AboutWindowTests.Find<TextBlock>( window, "background_status" ).Text ?? "";

    private static void AssertCompleteButtonCaption( Window window, string label )
    {
        var button = AboutWindowTests.Find<Button>( window, "background_RemoveDesktopEntry" );
        var caption = button.GetVisualDescendants( ).OfType<TextBlock>( ).Single( block => block.Text == label );
        Assert.InRange( caption.TextLayout.Height, 0, caption.Bounds.Height + CaptionToleranceDips );
        Assert.InRange( caption.TextLayout.WidthIncludingTrailingWhitespace, 0, caption.Bounds.Width + CaptionToleranceDips );
    }

    private static async Task Ready( Window window ) =>
        await PresetsTestHost.UntilAsync( ( ) => AboutWindowTests.Find<Button>( window, "background_Status" ).IsEffectivelyEnabled );

    private static async Task Refresh( Window window )
    {
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "background_Status" ) );
        await Ready( window );
    }
}
