using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Shortcuts;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

internal sealed class OnboardingStartup( AppPaths paths, OwnerCompletionQueue<OwnerResult> completions ) : IDisposable
{
    private readonly CancellationTokenSource _stop = new( );

    private OnboardingStore? _store;

    private long _releaseNoticeRevision;

    internal Task LoadWork { get; set; } = Task.CompletedTask;

    internal Task ReleaseNoticeWork { get; set; } = Task.CompletedTask;

    /// <summary>
    /// Reads <c>onboarding.json</c> off the owner thread, so opening never waits for it; until it arrives neither the tour nor a tip shows.
    /// A profile used before the tour existed counts as toured: one with a session, toolbar state, a style library or a session list. They
    /// are looked for here, before this run writes any of them.
    /// </summary>
    internal void Load( bool restoredSession, Func<string, CancellationToken, Task<ShortcutSetup>> detectShortcutSetup )
    {
        var existing = restoredSession ||
                       File.Exists( paths.DefaultSession ) ||
                       File.Exists( paths.Ui ) ||
                       File.Exists( paths.Styles ) ||
                       File.Exists( paths.Catalogue );

        var store = new OnboardingStore( paths.Onboarding );
        _store = store;
        var stop = _stop.Token;
        LoadWork = Task.Run( async ( ) =>
        {
            var document = store.Load( existing );
            try
            {
                var desktop = await ReadTourDesktopAsync( paths, detectShortcutSetup, stop )
                    .ConfigureAwait( false );

                var import = document is { Tour: TourProgress.Pending, ImportAnswered: false } ? ReadTourImport( ) : null;

                completions.Post( new OnboardingFound( document, desktop.BackgroundInstalled, desktop.DesktopEntryInstalled, desktop.ToggleKey, import ) );
            }
            catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
            {
            }

            WhatsNewStore.Seed( paths, AppBuild.InformationalVersion );
        } );
    }

    /// <summary>The saved state arrives; a save of what a tour replayed meanwhile did goes out with it.</summary>
    internal void Configure( OnboardingFound found, OwnerContext context, DesktopIntegration desktop, bool openingFinished )
    {
        desktop.ConfigureTourDesktop( found.BackgroundInstalled, found.DesktopEntryInstalled, found.ToggleKey );
        if ( found.Import is { } import )
        {
            context.Controller.ConfigureTourImport( import );
        }

        context.Host.Run( context.Controller.ConfigureOnboarding( found.Document, offerBackground: !context.Launch.Daemon, showing: openingFinished ) );

        ReadReleaseNotice( context, openingFinished );
    }

    /// <summary>Read the marker for this showing at opening and again when Settings gives the overlay back.</summary>
    internal void ReadReleaseNotice( OwnerContext context, bool openingFinished, bool afterSettings = false )
    {
        if ( !openingFinished || context.Host.Overlay is not { } overlay || context.Controller.OnboardingProgress is not { } progress )
        {
            return;
        }

        if ( afterSettings )
        {
            // The old candidate can become eligible as soon as the overlay returns.
            _releaseNoticeRevision++;
            context.Host.Run( context.Controller.OfferInstalledRelease( null ) );
        }

        var revision = _releaseNoticeRevision;
        var previous = ReleaseNoticeWork;
        var work = Task.Run( ( ) =>
        {
            var release = WhatsNewStore.PendingNotice( paths, AppBuild.InformationalVersion, progress.LastNotifiedRelease );
            completions.Post( new InstalledReleaseFound( overlay, release, revision ) );
        } );

        ReleaseNoticeWork = previous.IsCompleted ? work : Task.WhenAll( previous, work );
    }

    internal void OfferReleaseNotice( InstalledReleaseFound found, OwnerContext context )
    {
        if ( !ReferenceEquals( found.Overlay, context.Host.Overlay ) || found.Revision != _releaseNoticeRevision )
        {
            return;
        }

        context.Host.Run( context.Controller.OfferInstalledRelease( found.Release ) );
    }

    internal void Save( SettingsCoordinator settings, OnboardingDocument document )
    {
        if ( _store is { } store )
        {
            settings.WriteSettings( SettingsWriteKind.TourProgress, ( ) => store.Save( document ) );
        }
    }

    internal void Cancel( )
    {
        try
        {
            _stop.Cancel( );
        }
        catch ( ObjectDisposedException )
        {
        }
    }

    public void Dispose( )
    {
        Cancel( );
        if ( LoadWork.IsCompleted )
        {
            _stop.Dispose( );
        }
    }

    private TourImportPreview? ReadTourImport( ) => OnboardingImport.Find( paths,
        Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ), Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.XDGCONFIGHOME ),
        Environment.GetEnvironmentVariable( ConfigTokens.EnvironmentNames.XDGDATAHOME ) );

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
}
