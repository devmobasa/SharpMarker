using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    [Theory]
    [InlineData( true, false )]
    [InlineData( false, false )]
    [InlineData( false, true )]
    public void TheFinalStepOffersYesAndNoAndRemembersTheAnswerAcrossReplay( bool enable, bool pointer )
    {
        var s = Scenario.Start( size: Screen );
        s.Effects.AddRange( s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true ).Effects );
        var card = Card( s )!;
        Assert.Equal( "Desktop integration · 0 of 3 done", card.Title );
        Assert.Equal( "Next · Space", card.NextLabel );
        Assert.Equal( "Set up…", card.LaterLabel );

        if ( pointer )
        {
            Click( s, TourCardLayout.NextBox( card.Panel ) );
        }
        else
        {
            s.Key( enable ? "Y" : "N" );
        }

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        Assert.True( Saved( s ).BackgroundAnswered );
        Assert.Equal( enable ? 1 : 0, s.Effects.OfType<SetupBackgroundMode>( ).Count( ) );
        s.Command( CommandNames.ReplayTour );
        Assert.Contains( "of 5", Card( s )!.Eyebrow );
    }

    [Fact]
    public void TheFinalStepDoesNotTakeAChordOrACharacterBeingTyped( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true );
        s.Key( "Ctrl+Y" );
        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        s.Command( CommandNames.EnterTextMode ).Press( 300, 500 ).Release( ).Text( "draft" ).Key( "Y" );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.NotNull( Card( s ) );
    }
}
