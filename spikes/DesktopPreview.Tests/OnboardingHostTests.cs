using System.Text.Json;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class OnboardingHostTests
{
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
