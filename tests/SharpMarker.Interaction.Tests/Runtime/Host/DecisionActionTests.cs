using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DecisionActionTests
{
    [Fact]
    public void ThreeActionsKeepTheirRolesAndOnlyTheConfirmedDestructiveActionRuns( )
    {
        var runtime = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
        DecisionAction primary = new( "primary", "Safe", DecisionRole.Primary, ( ) => Outcome.Consumed );
        DecisionAction secondary = new( "secondary", "Other", DecisionRole.Secondary, ( ) => Outcome.Consumed );
        DecisionAction destructive = new( "destructive", "Remove", DecisionRole.Destructive, ( ) => Outcome.With( new Exit( "removed" ) ), "Remove it?" );
        runtime.Decisions.Offer( new( DecisionKind.RecoveryCopies, "condition", "Waiting", [primary, secondary, destructive] ) );
        runtime.SettleWithoutOutcome( );

        Assert.Contains( runtime.Build( ), node => node.Payload is WidgetVisual { Label: "Safe", Primary: true, Positive: false } );
        Assert.Contains( runtime.Build( ), node => node.Payload is WidgetVisual { Label: "Other", Destructive: false, Primary: false } );
        Assert.Contains( runtime.Build( ), node => node.Payload is WidgetVisual { Label: "Remove", Destructive: true } );
        Assert.Contains( runtime.Build( ), node => node.Payload is WidgetVisual { Label: "Later", Primary: false } );

        var entry = runtime.Decisions.Current!;
        var asked = runtime.Decisions.Activate( entry, 2 );
        Assert.Empty( asked.Effects );
        Assert.Contains( runtime.Build( ), node => node.Payload is WidgetVisual { Label: "Keep", Primary: true, Positive: false } );
        var confirmed = runtime.Decisions.Activate( entry, 2 );

        Assert.Single( confirmed.Effects.OfType<Exit>( ) );
        runtime.SettleAfterChange( confirmed );
        Assert.Null( runtime.Decisions.Current );
    }

    [Fact]
    public void ADecisionCannotContainTwoDestructiveActions( )
    {
        DecisionAction primary = new( "primary", "Safe", DecisionRole.Primary, ( ) => Outcome.Consumed );
        DecisionAction destructive = new( "destructive", "Remove", DecisionRole.Destructive, ( ) => Outcome.Consumed, "Remove it?" );

        Assert.Throws<ArgumentException>( ( ) => new Decision( DecisionKind.RecoveryCopies, "condition", "Waiting", [primary, destructive, destructive] ) );
    }
}
