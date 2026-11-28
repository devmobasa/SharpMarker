using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// A worker's progress report settles the controller as an input does, and the application carries out what that settles: a tip that comes
/// due on the report is counted on disk, so it does not come back after a restart.
/// </summary>
[Collection( "Native overlay" )]
public sealed class WorkerProgressEffectsTests
{
    private const string ShortcutTip = "shortcut-tip";

    [Fact]
    public void AToolbarReminderThatComesDueOnExportProgressIsSaved( )
    {
        var time = new ManualTimeProvider( );
        string? onboardingPath = null;
        ConfigurationStore? store = null;
        using var daemon = new DaemonControlTests.Daemon( time: time, prepare: ( paths, config ) =>
        {
            onboardingPath = paths.Onboarding;
            store = config;
            PrepareTouredProfileWithoutHints( paths, config );
        } );

        var onboarding = new OnboardingStore( Assert.IsType<string>( onboardingPath ) );
        var configStore = Assert.IsType<ConfigurationStore>( store );
        var app = daemon.Controller;

        // The profile's onboarding arrives and the overlay shows; with hints off, hiding the toolbar shows no reminder.
        daemon.DrainUntil<OnboardingFound>( _ => true );
        daemon.Run( app.BeginOnboardingShowing( ) );
        daemon.Run( app.Execute( CommandNames.ToggleToolbar ) );
        DrawStroke( daemon, time );

        // A PDF export starts; this test stands in for its worker.
        var export = Assert.Single( app.Execute( CommandNames.SaveScenePdf ).Effects.OfType<SavePdf>( ) );

        // Hints come on through a reload, which restores the hidden toolbar only after onboarding has settled: the reminder waits.
        var config = configStore.Load( ).Config;
        Assert.True( configStore.Save( config with { Overlay = config.Overlay with { OnboardingHints = true } } ).Success );
        daemon.Handle( new ConfigChanged( configStore.Load( ) ) );

        Assert.False( app.State.Toolbar.Visible );
        Assert.False( IsTipShown( app ) );

        daemon.Handle( new ServiceProgress( export.Operation, 1, 1 ) );

        // Spun for rather than drained: another result handled now could save the count the report should have saved.
        Assert.True( IsTipShown( app ) );
        Assert.True( SpinWait.SpinUntil( ( ) => daemon.SettingsWritten, TimeSpan.FromSeconds( 10 ) ) );
        Assert.Equal( 1, onboarding.Load( existingProfile: true ).Discovery.Counts.GetValueOrDefault( DiscoveryTip.ToolbarHidden ) );
    }

    private static void PrepareTouredProfileWithoutHints( AppPaths paths, ConfigurationStore config )
    {
        Assert.True( new OnboardingStore( paths.Onboarding ).Save( new( ) { Tour = TourProgress.Completed } ).Success );

        var saved = config.Load( ).Config;
        Assert.True( config.Save( saved with { Overlay = saved.Overlay with { OnboardingHints = false } } ).Success );
    }

    /// <summary>A stroke on the page, so it has something to export.</summary>
    private static void DrawStroke( DaemonControlTests.Daemon daemon, ManualTimeProvider time )
    {
        var app = daemon.Controller;
        daemon.Run( app.Handle( new PointerButton( time.Timestamp, new( 300, 270 ), MouseButton.Left, true, Modifiers.None ) ) );
        daemon.Run( app.Handle( new PointerMoved( time.Timestamp, new( 400, 340 ), PointerButtons.Left, Modifiers.None ) ) );
        daemon.Run( app.Handle( new PointerButton( time.Timestamp, new( 400, 340 ), MouseButton.Left, false, Modifiers.None ) ) );
    }

    private static bool IsTipShown( InteractionController app ) => app.State.Surfaces.Items.Any( surface => surface.Id.Value == ShortcutTip );
}
