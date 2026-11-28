using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class DecisionCardTests
{
    [Fact]
    public void AKeptTakeReturnsWithItsFactsAndWithoutPrivatePaths( )
    {
        var s = Scenario.Start( );
        RecordingFacts facts = new( "/private/take/identity", 1, DateTimeOffset.UtcNow.AddMinutes( -8 ), TimeSpan.FromMinutes( 8 ), 124000000 );
        s.App.RecordingFound( facts );

        Assert.Contains( "8 min", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( "124 MB", s.DisplayText( ), StringComparison.Ordinal );
        Assert.DoesNotContain( "/private", s.DisplayText( ), StringComparison.Ordinal );

        s.Command( CommandNames.RecoverRecording );

        Assert.Null( s.App.RecordingCondition );
        Assert.DoesNotContain( "recoveries", s.Surfaces );
        s.App.RecordingFound( facts );

        Assert.Equal( facts.Condition, s.App.RecordingCondition );
        Assert.Single( s.App.Build( ), node => node.Key.Owner == "recoveries" );
        Assert.Contains( "8 min", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Fact]
    public void RecordingAndRecoveryConditionsWaitInTheirOwnSlot( )
    {
        var s = Scenario.Start( );
        s.App.RecordingFound( );
        s.App.ShowRecoveryNotice( 2 );

        Assert.Contains( Labels( s ), label => label.Contains( "1 of 2", StringComparison.Ordinal ) );
        Assert.Contains( "Recover", Labels( s ) );
        Assert.Contains( "Discard", Labels( s ) );

        s.Command( CommandNames.NewScene ).Command( CommandNames.DeleteScene );

        Assert.Contains( "page-deleted", s.Surfaces );
        Assert.Contains( "Recover", Labels( s ) );
    }

    [Fact]
    public void DiscardAsksAndKeepReturnsWithoutDeleting( )
    {
        var s = Scenario.Start( );
        s.App.RecordingFound( );
        s.Command( CommandNames.DiscardRecording );

        Assert.DoesNotContain( s.Effects, effect => effect is DiscardScreenRecording );
        Assert.Contains( "Keep", Labels( s ) );

        Click( s, "Keep" );

        Assert.True( s.App.State.UnfinishedRecording );
        Assert.Contains( "Recover", Labels( s ) );
        Click( s, "Discard" );
        Click( s, "Delete" );

        Assert.Single( s.Effects.OfType<DiscardScreenRecording>( ) );
    }

    [Theory]
    [InlineData( DecisionPosition.BottomLeft, 8, 468 )]
    [InlineData( DecisionPosition.BottomRight, 340, 468 )]
    [InlineData( DecisionPosition.TopCenter, 174, 8 )]
    public void TheCardUsesTheConfiguredPosition( DecisionPosition position, float left, float top )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { DecisionPosition = position } } );
        s.App.ShowRecoveryNotice( 2 );
        var card = s.App.Build( ).Single( node => node.Key.Owner == "recoveries" );

        Assert.Equal( left, card.Bounds.Left );
        Assert.Equal( top, card.Bounds.Top );
    }

    [Theory]
    [InlineData( DecisionLater.UntilRestart, false, false )]
    [InlineData( DecisionLater.UntilNextOpening, true, true )]
    [InlineData( DecisionLater.UntilChanged, false, true )]
    public void LaterKeepsItsPolicyAcrossOpeningsAndConditionChanges( DecisionLater policy, bool afterOpening, bool afterChange )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { DecisionLater = policy } } );
        s.App.ShowRecoveryNotice( 2, "initial" );
        Click( s, "Later" );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        Assert.Contains( "1 waiting", s.DisplayText( ), StringComparison.Ordinal );
        s.App.BeginOnboardingShowing( );
        Assert.Equal( afterOpening, s.Surfaces.Contains( "recoveries" ) );

        s.App.ShowRecoveryNotice( 2, "changed" );

        Assert.Equal( afterChange, s.Surfaces.Contains( "recoveries" ) );
        s.Command( CommandNames.ShowWaitingMessages );
        Assert.Contains( "recoveries", s.Surfaces );
    }

    [Fact]
    public void EscapeOnlyDefersTheCardWithExplicitKeyboardFocus( )
    {
        var s = Scenario.Start( );
        s.App.ShowRecoveryNotice( 2 );
        s.Key( "Escape" ).Key( "Escape", pressed: false );

        Assert.Contains( "recoveries", s.Surfaces );
        s.Command( CommandNames.ShowWaitingMessages ).Key( "Escape" ).Key( "Escape", pressed: false );
        Assert.DoesNotContain( "recoveries", s.Surfaces );

        s.Command( CommandNames.ShowWaitingMessages ).Key( "Tab" ).Key( "Tab", pressed: false ).Key( "Enter" );

        Assert.Single( s.Effects.OfType<DismissRecoveries>( ) );
        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Fact]
    public void AConditionRemovedElsewhereClosesItsCardAndCounter( )
    {
        var s = Scenario.Start( );
        s.App.RecordingFound( );
        Click( s, "Later" );
        s.App.RecordingFound( null );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        Assert.DoesNotContain( "waiting", s.DisplayText( ), StringComparison.Ordinal );
        Assert.False( s.App.State.UnfinishedRecording );
    }

    private static string[] Labels( Scenario s ) => s.App.Build( )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Select( visual => visual.Label )
        .ToArray( );

    private static void Click( Scenario s, string label )
    {
        var node = s.App.Build( ).Single( node => node.Payload is WidgetVisual visual && visual.Label == label );
        var point = node.Bounds.Center + node.Offset;

        s.Press( point.X, point.Y ).Release( );
    }
}
