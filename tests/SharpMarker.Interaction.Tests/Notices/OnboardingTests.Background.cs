using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    [Theory]
    [InlineData( true, false )]
    [InlineData( false, false )]
    [InlineData( true, true )]
    [InlineData( false, true )]
    public void TheFinalStepOffersYesAndNoAndRemembersTheAnswerAcrossReplay( bool enable, bool pointer )
    {
        var s = Scenario.Start( size: Screen );
        s.Effects.AddRange( s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true ).Effects );
        var card = Card( s )!;
        Assert.Equal( "Keep Wayscriber ready?", card.Title );
        Assert.Equal( "Yes (Y)", card.NextLabel );
        Assert.Equal( "No (N)", card.LaterLabel );

        if ( pointer )
        {
            Click( s, enable ? TourCardLayout.NextBox( card.Panel ) : TourCardLayout.LaterBox( card.Panel ) );
        }
        else
        {
            s.Key( enable ? "Y" : "N" );
        }

        Assert.Null( Card( s ) );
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
