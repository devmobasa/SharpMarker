using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private OnboardingStore? _onboarding;

    private Task _onboardingWork = Task.CompletedTask;

    private long _releaseNoticeRevision;

    /// <summary>
    /// Reads <c>onboarding.json</c> off the owner thread, so opening never waits for it; until it arrives neither the tour nor a tip shows.
    /// A profile used before the tour existed counts as toured: one with a session, toolbar state, a style library or a session list. They
    /// are looked for here, before this run writes any of them.
    /// </summary>
    private void LoadOnboarding( bool restoredSession, Func<string, CancellationToken, Task<ShortcutSetup>> detectShortcutSetup )
    {
        var existing = restoredSession ||
                       File.Exists( _paths.DefaultSession ) ||
                       File.Exists( _paths.Ui ) ||
                       File.Exists( _paths.Styles ) ||
                       File.Exists( _paths.Catalogue );

        var store = new OnboardingStore( _paths.Onboarding );
        _onboarding = store;
        _onboardingWork = Task.Run( async ( ) =>
        {
            var document = store.Load( existing );
            var desktop = await ReadTourDesktopAsync( _paths, detectShortcutSetup, CancellationToken.None )
                .ConfigureAwait( false );

            var import = document is { Tour: TourProgress.Pending, ImportAnswered: false } ? ReadTourImport( ) : null;

            _completions.Post( new OnboardingFound( document, desktop.BackgroundInstalled, desktop.DesktopEntryInstalled, desktop.ToggleKey, import ) );

            WhatsNewStore.Seed( _paths, AppBuild.InformationalVersion );
        } );
    }

    /// <summary>The saved state arrives; a save of what a tour replayed meanwhile did goes out with it.</summary>
    private void ConfigureOnboarding( OnboardingFound found )
    {
        Desktop.ConfigureTourDesktop( found.BackgroundInstalled, found.DesktopEntryInstalled, found.ToggleKey );
        if ( found.Import is { } import )
        {
            _controller.ConfigureTourImport( import );
        }

        Run( _controller.ConfigureOnboarding( found.Document, offerBackground: !_daemonMode, showing: _failures.OpeningFinished ) );

        ReadReleaseNotice( );
    }

    /// <summary>Read the marker for this showing at opening and again when Settings gives the overlay back.</summary>
    private void ReadReleaseNotice( bool afterSettings = false )
    {
        if ( !_failures.OpeningFinished || Overlay is not { } overlay || _controller.OnboardingProgress is not { } progress )
        {
            return;
        }

        if ( afterSettings )
        {
            // The old candidate can become eligible as soon as the overlay returns.
            _releaseNoticeRevision++;
            Run( _controller.OfferInstalledRelease( null ) );
        }

        var revision = _releaseNoticeRevision;
        _ = Task.Run( ( ) =>
        {
            var release = WhatsNewStore.PendingNotice( _paths, AppBuild.InformationalVersion, progress.LastNotifiedRelease );
            _completions.Post( new InstalledReleaseFound( overlay, release, revision ) );
        } );
    }

    private void OfferReleaseNotice( InstalledReleaseFound found )
    {
        if ( !ReferenceEquals( found.Overlay, Overlay ) || found.Revision != _releaseNoticeRevision )
        {
            return;
        }

        Run( _controller.OfferInstalledRelease( found.Release ) );
    }

    private TourImportPreview? ReadTourImport( ) => OnboardingImport.Find( _paths,
        Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ), Environment.GetEnvironmentVariable( EnvironmentNames.XDGCONFIGHOME ),
        Environment.GetEnvironmentVariable( EnvironmentNames.XDGDATAHOME ) );

    internal static async Task<TourDesktopFound> ReadTourDesktopAsync( AppPaths paths,
        Func<string, CancellationToken, Task<ShortcutSetup>> detectShortcutSetup, CancellationToken stop )
    {
        var installed = File.Exists( paths.ServiceUnit );
        var desktop = DesktopEntries.Find( paths.DesktopEntry, paths.DataDirectories ) is not null;

        var setup = await detectShortcutSetup( HyprlandBindText.InstalledLauncher( ), stop )
            .ConfigureAwait( false );

        var toggleKey = await TourToggleBindingAsync( setup, stop )
            .ConfigureAwait( false );

        return new( installed, desktop, toggleKey );
    }

    internal static async Task<string?> TourToggleBindingAsync( ShortcutSetup setup, CancellationToken stop = default )
    {
        if ( setup.Backend == ShortcutBackend.Manual )
        {
            var binds = await HyprlandBinds.ReadAsync( stop )
                .ConfigureAwait( false );

            return TourToggleBinding( binds );
        }

        try
        {
            var readback = await setup.ReadAsync( stop )
                .ConfigureAwait( false );

            return readback.Binding;
        }
        catch ( IOException )
        {
            return null;
        }
    }

    internal static string? TourToggleBinding( HyprlandBindsReading reading )
    {
        foreach ( var bind in reading.Binds )
        {
            if ( !IsToggleBinding( bind ) )
            {
                continue;
            }

            return bind.Modifiers == HyprlandModifiers.None ? bind.Key : $"{bind.Modifiers}+{bind.Key}".Replace( ", ", "+", StringComparison.Ordinal );
        }

        return null;
    }

    private static bool IsToggleBinding( HyprlandBind bind ) =>
        bind.Key.Length > 0 && bind.TakesKeyFirst && bind.RunsSharpMarker && EndsWithToggle( bind.Arg );

    private static bool EndsWithToggle( string command )
    {
        var words = command.AsSpan( ).TrimEnd( );
        var last = words.LastIndexOfAny( ' ', '\t' ) + 1;

        return words[last..] is CommandLineNames.DaemonToggle or CliOptions.Toggle;
    }

    private void SaveOnboarding( OnboardingDocument document )
    {
        if ( _onboarding is { } store )
        {
            Settings.WriteSettings( SettingsWriteKind.TourProgress, ( ) => store.Save( document ) );
        }
    }
}
