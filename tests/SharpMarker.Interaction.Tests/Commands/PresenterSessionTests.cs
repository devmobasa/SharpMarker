using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every owner of a resource Presenter mode may turn on against every event: Presenter mode turning it on takes it whoever had it, a hand
/// choice takes it from anyone, and a release gives back only what Presenter mode had, leaving a hand choice as chosen.
/// </summary>
public sealed class PresenterSessionTests
{
    private const string Untouched = nameof( Ownership.Untouched );

    private const string Presenter = nameof( Ownership.Presenter );

    private const string Chosen = nameof( Ownership.Chosen );

    private const string TurnedOn = nameof( OwnershipEvent.TurnedOn );

    private const string Released = nameof( OwnershipEvent.Released );

    private const string ChoseByHand = nameof( OwnershipEvent.Chosen );

    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Untouched, TurnedOn, Presenter },
        { Untouched, Released, Untouched },
        { Untouched, ChoseByHand, Chosen },
        { Presenter, TurnedOn, Presenter },
        { Presenter, Released, Untouched },
        { Presenter, ChoseByHand, Chosen },
        { Chosen, TurnedOn, Presenter },
        { Chosen, Released, Chosen },
        { Chosen, ChoseByHand, Chosen }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachOwnerAnswersEachEventAsTheTableSays( string owner, string change, string expected )
    {
        var after = PresenterSession.After( Enum.Parse<Ownership>( owner ), Enum.Parse<OwnershipEvent>( change ) );

        Assert.Equal( Enum.Parse<Ownership>( expected ), after );
    }

    /// <summary>A change to one resource leaves the others and the behaviour applied as they are; one that changes nothing is the same session.</summary>
    [Fact]
    public void AChangeToOneResourceLeavesTheRestOfTheSession( )
    {
        var session = PresenterSession.Fresh
            .After( PresenterToolBehavior.Laser )
            .After( PresenterResource.Hud, OwnershipEvent.TurnedOn );

        var chosen = session.After( PresenterResource.Laser, OwnershipEvent.Chosen );

        Assert.Equal( new PresenterSession( Ownership.Untouched, Ownership.Presenter, Ownership.Chosen, PresenterToolBehavior.Laser ), chosen );
        Assert.Same( chosen, chosen.After( PresenterResource.Clicks, OwnershipEvent.Released ) );
        Assert.Same( chosen, chosen.After( PresenterToolBehavior.Laser ) );
    }
}
