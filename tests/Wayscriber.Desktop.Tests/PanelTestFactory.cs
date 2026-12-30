using System.Reflection;
using Avalonia.Controls;
using Wayscriber.Config;
using Wayscriber.Config.Storage;

namespace Wayscriber.Desktop.Tests;

/// <summary>Headless windows have no CGDirectDisplayID or native compositor. Other panel tests use immediate framework acknowledgements.</summary>
internal static class PanelTestFactory
{
    private const string RecoveryField = "_recovery";

    internal static PreviewPanel Create( bool windowed, Action quit, PreviewSession? session = null, IPreviewDialogs? dialogs = null,
        string? settingsPath = null, IPreviewLifecycleSource? lifecycleSource = null, IPreviewComposition? composition = null,
        bool windowedSample = true, PreviewShortcutRegister? shortcutRegister = null, TimeProvider? readinessTime = null, bool seedOnboarding = true,
        FileOperations? files = null )
    {
        var temporary = settingsPath is null ? new PreviewTemporaryDirectory( ) : null;
        var path = settingsPath ?? temporary!.File( "settings.json" );
        if ( seedOnboarding )
        {
            var profile = AppPaths.ForProfile( Path.GetDirectoryName( path )! );
            new OnboardingStore( profile.Onboarding ).Load( existingProfile: true );
        }

        // Drawing readiness runs on a clock only a test moves: on a loaded machine the real second it allows can pass before the first frame,
        // and the expired showing hides the overlay and cancels the input a test holds.
        var panel = new PreviewPanel( new PreviewPanelOptions( windowed ) { SettingsPath = path, WindowedSample = windowedSample }, quit, session,
            new PreviewPanelServices
            {
                Dialogs = dialogs,
                Lifecycle = lifecycleSource,
                Displays = new WindowedDisplays( ),
                Composition = composition ?? new ImmediateComposition( ),
                ShortcutRegister = shortcutRegister,
                Time = readinessTime ?? new ReadinessTestTime( ),
                Files = files
            } );

        panel.Closed += ( _, _ ) => temporary?.Dispose( );

        return panel;
    }

    /// <summary>
    /// Disposes and closes the panel when the test ends, as tests that close it in a finally block do. Closing also removes the profile
    /// folder this factory made for it.
    /// </summary>
    internal static IDisposable Closing( PreviewPanel panel ) => new PanelClosing( panel );

    /// <summary>Exposes the recovery attempts that panel tests need to observe.</summary>
    internal static PreviewRecovery RecoveryOf( PreviewPanel panel )
    {
        var field = typeof( PreviewPanel ).GetField( RecoveryField, BindingFlags.Instance | BindingFlags.NonPublic );
        Assert.NotNull( field );

        return Assert.IsType<PreviewRecovery>( field.GetValue( panel ) );
    }

    private sealed class PanelClosing( PreviewPanel panel ) : IDisposable
    {
        public void Dispose( )
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private sealed class WindowedDisplays : IPreviewDisplays
    {
        public IReadOnlyList<PreviewDisplay> Read( ) => [DisplayTestHost.BuiltIn with { BackingScale = 1 }];

        public void Place( Window window, PreviewDisplay display, bool windowed )
        {
        }

        public bool IsValid( Window window, PreviewDisplay display, bool windowed ) => window.ClientSize.Width > 0 && window.ClientSize.Height > 0;

        public void SetInput( Window window, bool drawing, bool windowed )
        {
        }

        public void ConfigurePanel( Window window )
        {
        }
    }
}
