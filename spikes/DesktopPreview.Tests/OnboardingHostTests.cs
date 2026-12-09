using System.Text.Json;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class OnboardingHostTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AReleaseCueWaitsForDrawingAndSkipsAReleaseAlreadySeenInSettings( bool visitedSettings )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var paths = AppPaths.ForProfile( directory.Root );
        var onboarding = new OnboardingDocument { Tour = TourProgress.Completed, Discovery = new( ) { Learned = [DiscoveryTip.Help] } };
        Assert.True( new OnboardingStore( paths.Onboarding ).Save( onboarding ).Success );
        WhatsNewStore.Seed( paths, "0.0.0" );

        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            await panel.SettingsSaved;

            Assert.NotNull( session.Preferences.ReleaseNotice );
            Assert.False( ReleaseCueShown( session ) );
            Assert.Null( ReadProgress( directory ).LastNotifiedRelease );

            if ( visitedSettings )
            {
                Assert.True( WhatsNewStore.Take( paths, PreviewBuild.Version ) );
                await panel.ReloadProfileAsync( );

                Assert.Null( session.Preferences.ReleaseNotice );
            }

            session.Restore( session.Snapshot );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );

            Assert.True( panel.IsDrawing );
            Assert.Equal( !visitedSettings, ReleaseCueShown( session ) );

            await panel.SettingsSaved;

            Assert.Equal( session.Preferences.ReleaseNotice, ReadProgress( directory ).LastNotifiedRelease );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task NewProfileTourProgressSurvivesRestartAndControllerReplacement( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        Assert.NotNull( Card( session ) );

        Next( session );
        await panel.SettingsSaved;

        var progress = ReadProgress( directory );
        Assert.Equal( 1, progress.Step );
        Assert.Equal( TourProgress.Pending, progress.Tour );

        session.Restore( session.Snapshot );
        Assert.Equal( "Colour and size", Card( session )!.Title );

        using var restarted = new PreviewSession( );
        restarted.ApplyPreferences( new PreviewProfile( directory.Root ).Load( ) );
        Assert.Equal( "Colour and size", Card( restarted )!.Title );
        Assert.False( restarted.HasChanges );
        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }

    [AvaloniaFact]
    public async Task HintsAreAnOrdinarySettingAndReplayStillWorksWhenTheyAreOff( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        var preferences = session.Preferences;
        var config = preferences.Authored;
        var off = config with { Overlay = config.Overlay with { OnboardingHints = false } };
        session.ApplyPreferences( preferences with { Authored = off } );
        session.Apply( Outcome.With( new SaveConfiguration( off ) ) );
        await panel.SettingsSaved;
        Assert.Null( Card( session ) );
        Assert.False( new PreviewProfile( directory.Root ).Load( ).Authored.Overlay.OnboardingHints );

        session.ApplyPreferences( session.Preferences with { Authored = config } );
        Assert.True( session.Controller.State.Config.Overlay.OnboardingHints );
        Assert.NotNull( Card( session ) );

        session.ApplyPreferences( session.Preferences with { Authored = off } );
        session.Execute( CommandNames.ReplayTour );
        Assert.NotNull( Card( session ) );
        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }

    [AvaloniaTheory]
    [InlineData( "ui.json", "{}" )]
    [InlineData( "recovery.json", "{}" )]
    [InlineData( "recovery.backup.json", "{}" )]
    [InlineData( "styles.json", "{}" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AnExistingMacProfileIsNotAutomaticallyToured( string file, string contents )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( file ), contents );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        Assert.Equal( TourProgress.Completed, ReadProgress( directory ).Tour );
        Assert.Null( Card( session ) );
        session.Execute( CommandNames.ReplayTour );
        Assert.NotNull( Card( session ) );
        await panel.CloseRecoveryAsync( );
        await panel.SettingsSaved;
    }

    [AvaloniaFact]
    public async Task OrderedOnboardingWritesDoNotOverwriteAnExternalEdit( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        session.Apply( Outcome.With( new SaveOnboarding( new( ) { Step = 1 } ), new SaveOnboarding( new( ) { Step = 2 } ) ) );
        await panel.SettingsSaved;
        Assert.Equal( 2, ReadProgress( directory ).Step );

        var external = new OnboardingStore( directory.File( "onboarding.json" ) );
        external.Load( false );
        Assert.True( external.Save( OnboardingDocument.Seen ).Success );
        session.Apply( Outcome.With( new SaveOnboarding( new( ) { Step = 3 } ) ) );
        await panel.SettingsSaved;

        Assert.Equal( TourProgress.Completed, ReadProgress( directory ).Tour );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task DamagedOnboardingStaysIntactAndDoesNotRestartTheTour( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "onboarding.json" );
        File.WriteAllText( path, "{damaged" );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        Assert.Null( Card( session ) );
        session.Execute( CommandNames.ReplayTour );
        Assert.NotNull( Card( session ) );
        Next( session );
        await panel.SettingsSaved;
        Assert.Equal( "{damaged", File.ReadAllText( path ) );
        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task DisposalCannotEnqueueAnotherTourWriteAfterTheFinalSettingsDrain( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        await panel.SettingsSaved;
        var drained = panel.SettingsSaved;
        await panel.CloseRecoveryAsync( );

        panel.Dispose( );
        var final = panel.SettingsSaved;
        await final;

        Assert.Same( drained, final );
    }

    [AvaloniaFact]
    public async Task AnEarlyReplayedTourKeepsItsProgressWhenTheProfileArrives( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        session.Execute( CommandNames.ReplayTour );
        Next( session );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );

        await panel.InitializeRecoveryAsync( );
        await panel.SettingsSaved;

        Assert.Equal( 1, ReadProgress( directory ).Step );
        Assert.Equal( "Colour and size", Card( session )!.Title );
        panel.HideOverlay( );
        await panel.SettingsSaved;
        await panel.CloseRecoveryAsync( );
    }

    private static bool ReleaseCueShown( PreviewSession session ) => session.Controller
        .Build( )
        .Any( node => node.Payload is StatusVisual status && status.Parts.Any( part => part.Segment.Action == StatusAction.WhatsNew ) );

    private static void Next( PreviewSession session )
    {
        var point = TourCardLayout.NextBox( Card( session )!.Panel ).Center;
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, point, MouseButton.Left, false, Modifiers.None ) );
    }

    private static OnboardingDocument ReadProgress( PreviewTemporaryDirectory directory ) =>
        JsonSerializer.Deserialize( File.ReadAllBytes( directory.File( "onboarding.json" ) ), OnboardingJson.Default.OnboardingDocument )!;

    private static TourCardVisual? Card( PreviewSession session ) => session.Controller
        .Build( )
        .Select( node => node.Payload )
        .OfType<TourCardVisual>( )
        .SingleOrDefault( );
}
