using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed class TourReadyTests
{
    [Fact]
    public void ReadyShowsTheRegisteredToggleAndOnlyEffectiveLocalBindings( )
    {
        var bindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty
            .Add( new( CommandIds.InputOpenCommandPalette ), ["Ctrl+P"] )
            .Add( new( CommandIds.EditUndo ), [] );

        var s = Scenario.Start( new AppConfig { Keybindings = bindings }, size: new( 1000, 700 ) );
        s.App.ConfigureTourDesktop( ( ) => "Super+G" );

        s.App.ConfigureOnboarding( new( ) { Step = 5 } );

        var card = Assert.IsType<TourCardVisual>( Card( s ) );
        Assert.Equal( "Wayscriber is ready", card.Title );
        Assert.Equal( ["Super+G", "Ctrl+P", "No shortcut"], card.Tasks.Select( task => task.Key ) );
    }

    [Fact]
    public void IntegrationCountsTheDesktopEntryAndRecognizedShortcut( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureTourDesktop( ( ) => "Super+G", integrationParts: 1 );

        s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true );

        Assert.Equal( "Desktop integration · 2 of 3 done", Card( s )!.Title );
    }

    [Fact]
    public void TryAgainOnTheReadyCardReopensPractice( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureOnboarding( new( ) { Step = 5 } );

        Click( s, TourCardLayout.LaterBox( Card( s )!.Panel ) );

        Assert.Equal( "Draw, then undo", Card( s )!.Title );
        Assert.False( s.App.State.Backdrop.IsLive );
    }

    [Fact]
    public void NextPassesAStepUnfinishedAndFinishOnTheLastEndsTheTour( )
    {
        var s = Toured( );

        for ( var step = 2; step <= 5; step++ )
        {
            Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );
            Assert.Equal( $"Tour · {step} of 5", Card( s )!.Eyebrow );
        }

        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, pressed: false );

        Assert.Null( Card( s ) );
        Assert.Equal( TourProgress.Completed, Saved( s )
            .Tour );
    }

    [Fact]
    public void HidingOnTheLastDrawingStepKeepsTheReadyCardForTheNextShowing( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureOnboarding( new( ) { Step = 4 } );

        var hidden = s.App.Suspend( );

        Assert.Equal( TourProgress.Pending, Assert.Single( hidden.Effects.OfType<SaveOnboarding>( ) )
            .Document.Tour );
    }

    [Fact]
    public void SetupOpensTheExistingBackgroundSettingsPage( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true );

        Click( s, TourCardLayout.LaterBox( Card( s )!.Panel ) );

        Assert.Equal( ConfiguratorSections.Background, Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Section );
        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
    }

    [Fact]
    public void FinishingIntegrationDuringASpaceHoldKeepsReadyUntilAFreshTap( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        string? bound = null;
        s.App.ConfigureTourDesktop( ( ) => bound, integrationParts: 2 );
        s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true );
        Assert.Equal( "Desktop integration · 2 of 3 done", Card( s )!.Title );

        s.Key( TestKeys.Space );
        bound = "Super+G";
        s.Key( TestKeys.Space, pressed: false );

        var ready = Assert.IsType<TourCardVisual>( Card( s ) );
        Assert.Equal( "Wayscriber is ready", ready.Title );
        Assert.Equal( bound, ready.Tasks[0].Key );

        s
            .Key( TestKeys.Space )
            .Key( TestKeys.Space, pressed: false );

        Assert.Null( Card( s ) );
    }

    [Fact]
    public void FinishingIntegrationWhileReadyKeepsTheCardAndItsBackButtonWorks( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        string? bound = null;
        s.App.ConfigureTourDesktop( ( ) => bound, integrationParts: 2 );
        s.App.ConfigureOnboarding( new( ) { Step = 6 }, offerBackground: true );

        bound = "Super+G";

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        Assert.Equal( bound, Card( s )!.Tasks[0].Key );
        Click( s, TourCardLayout.BackBox( Card( s )!.Panel ) );
        Assert.Equal( "Hide and come back", Card( s )!.Title );
    }
}
