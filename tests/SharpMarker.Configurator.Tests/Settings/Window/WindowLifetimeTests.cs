using Avalonia.Headless;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

/// <summary>Runtime retirement runs between headless dispatches, without another test using Avalonia's global services.</summary>
[CollectionDefinition( nameof( WindowLifetimeTests ), DisableParallelization = true )]
[Collection( nameof( WindowLifetimeTests ) )]
[Trait( "Category", "MacKnownFailure" )]
public sealed class WindowLifetimeTests
{
    private const int RetiredRuntimes = 3;

    private const int CollectionAttempts = 3;

    [Fact]
    public async Task ClosedSettingsWindowsDoNotKeepTheirRetiredDispatchersAlive( )
    {
        var session = HeadlessUnitTestSession.GetOrStartForAssembly( typeof( TestApplicationBuilder ).Assembly );

        // Process-wide control themes bind to their first dispatcher. Warm them before measuring retired window runtimes.
        await session.Dispatch( OpenAndClose, TestContext.Current.CancellationToken );

        var retired = new List<WeakReference>( );
        for ( var index = 0; index < RetiredRuntimes; index++ )
        {
            retired.Add( await session.Dispatch( OpenAndClose, TestContext.Current.CancellationToken ) );
        }

        // Replace the last runtime too: Avalonia keeps its current compositor until the next application starts.
        await session.Dispatch( ( ) => { }, TestContext.Current.CancellationToken );

        for ( var attempt = 0; attempt < CollectionAttempts; attempt++ )
        {
            GC.Collect( );
            GC.WaitForPendingFinalizers( );
        }

        Assert.All( retired, dispatcher => Assert.False( dispatcher.IsAlive, "A closed Settings runtime is still rooted." ) );
    }

    private static WeakReference OpenAndClose( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-window-lifetime-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            var window = new EditorWindow( document, ConfiguratorText.English, section: SettingsCatalogNames.Toolbar )
            {
                DiagnosticsSource = _ => Task.FromResult<DoctorReport?>( null )
            };

            try
            {
                window.Show( );
                window.UpdateLayout( );

                // Pages are built when they first show; visit each, so every page's controls live and retire with the window.
                foreach ( var section in SettingsSections.Order )
                {
                    EditorTests.SelectSection( window, section );
                }

                AvaloniaHeadlessPlatform.ForceRenderTimerTick( );
            }
            finally
            {
                window.Close( );
                Dispatcher.UIThread.RunJobs( );
                AvaloniaHeadlessPlatform.ForceRenderTimerTick( );
            }

            return new WeakReference( Dispatcher.UIThread );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
