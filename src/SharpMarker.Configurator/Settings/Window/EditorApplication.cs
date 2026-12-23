using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Foundation;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

internal sealed class EditorApplication( string? path, PickerOwner owner, bool ownerBound, string? section, string? search, string? language,
    ConfiguratorFieldTarget? field, AppPaths paths, WindowsRunLog? log = null ) : Application
{
    public override void Initialize( )
    {
        Styles.Add( new FluentTheme( ) );
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted( )
    {
        if ( ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop )
        {
            if ( owner.Ended )
            {
                desktop.Shutdown( 1 );

                return;
            }

            var document = new ConfigurationDocument( new( paths, path ) );
            var styles = new StyleLibraryDocument( new StyleLibraryStore( paths.Styles ) );
            var preferredLanguage = OperatingSystem.IsMacOS( ) ? PlatformSettings?.PreferredApplicationLanguage : null;
            var environment = UiLanguageEnvironment.Read( Environment.GetEnvironmentVariable ) with { PreferredApplicationLanguage = preferredLanguage };
            var text = ConfiguratorLanguage.Resolve( language ?? document.Config.Ui.Language, environment );
            var windows = OperatingSystem.IsWindows( );
            if ( windows )
            {
                SystemFontCatalog.SetWindowsFamilies( Avalonia.Media.FontManager.Current.SystemFonts.Select( font => new FontFamily( font.Name ) ) );
            }

            var sessions = new SavedSessionsSource( new SessionLibrary( paths.Catalogue ), CompanionPlatform.RevealAsync );
            var window = new EditorWindow( document, text, ConfiguratorLanguages.Shipped, ownerBound, section, search, styles, environment, field,
                hyprland: OperatingSystem.IsLinux( ) ? HyprlandKeySource.Live( ) : null, savedSessions: sessions,
                macPreview: OperatingSystem.IsMacOS( ), windowsPreview: windows )
            { IsEnabled = false };

            if ( windows )
            {
                window.WindowsLog = new( ( ) => WindowsFolderOpener.Open( WindowsRunLog.DirectoryFor( paths ) ), log );
            }

            KeepEditsOnExit( owner, window );
            if ( ownerBound )
            {
                if ( !windows )
                {
                    window.MonitorSettings.Request = CompanionHost.Emit;
                }

                owner.MonitorsChanged += window.MonitorSettings.Update;
                window.Closed += ( _, _ ) => owner.MonitorsChanged -= window.MonitorSettings.Update;
                if ( owner.Monitors is { } discovery )
                {
                    window.MonitorSettings.Update( discovery );
                }
            }

            _ = FollowMotionPreferenceAsync( window );
            window.Opened += async ( _, _ ) =>
            {
                if ( !windows )
                {
                    CompanionHost.Emit( new PngPickerMessage.Ready( ) );
                }

                try
                {
                    await document.LoadAsync( );
                    await styles.LoadAsync( );
                    await window.Saving.Draft.OpenAsync( new( paths, document.WritePath ) );

                    var releaseSection = await Task.Run( ( ) => TakeWhatsNewSection( paths, CompanionLaunch.OwnBuild, section, search ) );
                    window.AcceptLoaded( ConfiguratorLanguage.Resolve( language ?? document.Config.Ui.Language, environment ), releaseSection );
                    window.IsEnabled = true;
                    StayOpenOnFailure( window );
                    FollowFiles( window );

                    if ( windows )
                    {
                        CompanionHost.Emit( new PngPickerMessage.Ready( ) );
                    }
                }
                catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
                {
                    CompanionHost.Emit( new PngPickerMessage.Failed( error.Message ) );
                    desktop.Shutdown( 1 );
                }
            };

            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted( );
    }

    /// <summary>Whatever ends Settings from outside, its owner or a signal, first keeps the unsaved edits and lets a save finish.</summary>
    internal static void KeepEditsOnExit( PickerOwner owner, EditorWindow window )
    {
        owner.BeforeExit = window.DrainSaveForOwnerExitAsync;

        // A Windows app of this kind gets no signals; its owner ends it through the pipe.
        if ( !OperatingSystem.IsWindows( ) )
        {
            var signals = new ExitSignals( window.DrainSaveForOwnerExitAsync );
            window.Closed += ( _, _ ) => signals.Dispose( );
        }
    }

    /// <summary>From now until the window closes, the pages follow what the overlay and other programs write to the files.</summary>
    private void FollowFiles( EditorWindow window )
    {
        var follower = new SettingsFileFollower( new( paths, path ), new( paths.Styles ), window.Saving );
        window.Closed += async ( _, _ ) => await follower.DisposeAsync( );
    }

    /// <summary>
    /// From now until the window closes, an exception that leaves a handler no longer ends Settings. Before that there is nothing to keep, and
    /// the owner is told that Settings could not start.
    /// </summary>
    internal static void StayOpenOnFailure( EditorWindow window )
    {
        void Survive( object sender, DispatcherUnhandledExceptionEventArgs args ) =>
            args.Handled = args.Handled || window.Saving.SurviveFailure( args.Exception );

        Dispatcher.UIThread.UnhandledException += Survive;
        window.Closed += ( _, _ ) => Dispatcher.UIThread.UnhandledException -= Survive;
    }

    /// <summary>An explicit destination always wins. The automatic card stays inside Settings.</summary>
    internal static string? TakeWhatsNewSection( AppPaths paths, string? build, string? section, string? search )
    {
        if ( section == ConfiguratorSections.WhatsNew && search is null )
        {
            WhatsNewStore.Take( paths, build );

            return null;
        }

        if ( section is not null || search is not null )
        {
            WhatsNewStore.Seed( paths, build );

            return null;
        }

        return WhatsNewStore.Take( paths, build ) ? ConfiguratorSections.WhatsNew : null;
    }

    /// <summary>
    /// Asks the desktop portal once whether to reduce motion, without holding up the window. Until it answers, and when it cannot, the
    /// spotlight fades as usual; the answer applies from the next reveal, on the UI thread.
    /// </summary>
    private static async Task FollowMotionPreferenceAsync( EditorWindow window )
    {
        if ( OperatingSystem.IsMacOS( ) || OperatingSystem.IsWindows( ) )
        {
            CompanionPlatform.FollowAppearance( window );

            return;
        }

        var appearance = await PortalMotionPreference.ReadAppearanceAsync( );
        window.ApplyReducedMotion( appearance.ReducedMotion );
        window.ApplyDesktopAppearance( appearance );
    }
}
