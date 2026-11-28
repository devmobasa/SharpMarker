namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every stage of the onboarding state's load against every event. A replay while waiting is remembered, so the state that arrives then
/// merges into the replayed tour; a replay once it has arrived changes nothing; a state that arrives again keeps the stage it found.
/// </summary>
public sealed class OnboardingLoadTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Waiting, TourReplayed, WaitingReplayed },
        { Waiting, StateArrived, Arrived },
        { WaitingReplayed, TourReplayed, WaitingReplayed },
        { WaitingReplayed, StateArrived, ArrivedAfterReplay },
        { Arrived, TourReplayed, Arrived },
        { Arrived, StateArrived, Arrived },
        { ArrivedAfterReplay, TourReplayed, ArrivedAfterReplay },
        { ArrivedAfterReplay, StateArrived, ArrivedAfterReplay }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStageAnswersEachEventAsTheTableSays( string stage, string change, string expected )
    {
        var after = Enum
            .Parse<OnboardingLoad>( stage )
            .After( Enum.Parse<OnboardingLoadEvent>( change ) );

        Assert.Equal( Enum.Parse<OnboardingLoad>( expected ), after );
    }

    [Fact]
    public void TheTableNamesEveryStageAgainstEveryEventOnce( )
    {
        var pairs = Transitions
            .Select( row => (row.Data.Item1, row.Data.Item2) )
            .ToArray( );

        Assert.Equal( Enum.GetValues<OnboardingLoad>( ).Length * Enum.GetValues<OnboardingLoadEvent>( ).Length, pairs.Distinct( ).Count( ) );
        Assert.Equal( pairs.Length, pairs.Distinct( ).Count( ) );
    }

    private const string Waiting = nameof( OnboardingLoad.Waiting );

    private const string WaitingReplayed = nameof( OnboardingLoad.WaitingReplayed );

    private const string Arrived = nameof( OnboardingLoad.Arrived );

    private const string ArrivedAfterReplay = nameof( OnboardingLoad.ArrivedAfterReplay );

    private const string TourReplayed = nameof( OnboardingLoadEvent.TourReplayed );

    private const string StateArrived = nameof( OnboardingLoadEvent.StateArrived );
}
