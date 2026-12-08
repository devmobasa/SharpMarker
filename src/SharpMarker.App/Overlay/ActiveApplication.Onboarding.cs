using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private OnboardingStore? _onboarding;

    private Task _onboardingWork = Task.CompletedTask;

    /// <summary>
    /// Reads <c>onboarding.json</c> off the owner thread, so opening never waits for it; until it arrives neither the tour nor a tip shows.
    /// A profile used before the tour existed counts as toured: one with a session, toolbar state, a style library or a session list. They
    /// are looked for here, before this run writes any of them.
    /// </summary>
    private void LoadOnboarding( bool restoredSession )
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
            var installed = File.Exists( _paths.ServiceUnit );
            var desktop = DesktopEntries.Find( _paths.DesktopEntry, _paths.DataDirectories ) is not null;
            var binds = await HyprlandBinds.ReadAsync( )
                .ConfigureAwait( false );

            var import = document is { Tour: TourProgress.Pending, ImportAnswered: false } ? ReadTourImport( ) : null;

            _completions.Post( new OnboardingFound( document, installed, desktop, TourToggleBinding( binds ), import ) );
        } );
    }

    /// <summary>The saved state arrives; a save of what a tour replayed meanwhile did goes out with it.</summary>
    private void ConfigureOnboarding( OnboardingFound found )
    {
        var installed = (found.BackgroundInstalled ? 1 : 0) + (found.DesktopEntryInstalled ? 1 : 0);
        _controller.ConfigureTourDesktop( ( ) => Desktop.Shortcuts?.ToggleState.TriggerDescription ?? found.ToggleKey, installed );
        if ( found.Import is { } import )
        {
            _controller.ConfigureTourImport( import );
        }

        var offer = !_daemonMode;
        foreach ( var effect in _controller.ConfigureOnboarding( found.Document, offer, _failures.OpeningFinished )
                     .Effects )
        {
            Effects( effect );
        }
    }

    private TourImportPreview? ReadTourImport( ) => OnboardingImport.Find( _paths,
        Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ), Environment.GetEnvironmentVariable( EnvironmentNames.XDGCONFIGHOME ),
        Environment.GetEnvironmentVariable( EnvironmentNames.XDGDATAHOME ) );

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
        bind.Key.Length > 0 && bind.TakesKeyFirst && bind.RunsSharpMarker && bind.Arg.EndsWith( CommandLineNames.DaemonToggle, StringComparison.Ordinal );

    private void SaveOnboarding( OnboardingDocument document )
    {
        if ( _onboarding is { } store )
        {
            Settings.WriteSettings( SettingsWriteKind.TourProgress, ( ) => store.Save( document ) );
        }
    }
}
