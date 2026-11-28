using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Sessions;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class DecisionCardTests
{
    [Fact]
    public void ADifferentRecordingConditionJoinsAfterOlderRecoveryCopies( )
    {
        var s = Scenario.Start( );
        s.App.RecordingFound( new( "A", 1, null, TimeSpan.Zero, 1 ) );
        s.App.RecordingFound( null );
        s.App.ShowRecoveryNotice( 2, "copies" );
        s.App.RecordingFound( new( "B", 1, null, TimeSpan.Zero, 2 ) );

        Assert.Contains( "Open sessions", Labels( s ) );
        Assert.DoesNotContain( "Recover", Labels( s ) );
        Assert.Contains( "1 of 2", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Fact]
    public void TheSameRecordingConditionReturnsToItsOriginalPlace( )
    {
        var s = Scenario.Start( );
        RecordingFacts facts = new( "A", 1, null, TimeSpan.Zero, 1 );
        s.App.RecordingFound( facts );
        s.App.ShowRecoveryNotice( 2, "copies" );
        s.Command( CommandNames.RecoverRecording );
        s.App.RecordingFound( facts );

        Assert.Contains( "Recover", Labels( s ) );
        Assert.DoesNotContain( "Open sessions", Labels( s ) );
        Assert.Contains( "1 of 2", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "recording" )]
    [InlineData( "recovery" )]
    [InlineData( "damaged" )]
    public void EveryDecisionChangesItsMessageAndActionsWithTheLanguage( string kind )
    {
        var s = Scenario.Start( );
        ShowCondition( s, kind );
        var english = s.DisplayText( );
        var oldAction = ActionLabel( UiText.English, kind );

        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );

        Assert.NotEqual( english, s.DisplayText( ) );
        Assert.DoesNotContain( oldAction, Labels( s ) );
        Assert.Contains( UiText.SimplifiedChinese.Decisions.Later, Labels( s ) );
        Assert.Contains( ActionLabel( UiText.SimplifiedChinese, kind ), Labels( s ) );
    }

    private static string ActionLabel( UiText text, string kind ) => kind switch
    {
        "recording" => text.Decisions.Recover,
        "recovery" => text.Decisions.OpenSessions,
        _ => text.Decisions.ReviewCopies
    };

    private static void ShowCondition( Scenario s, string kind )
    {
        switch ( kind )
        {
            case "recording":
                s.App.RecordingFound( new( "A", 1, null, TimeSpan.Zero, 1 ) );

                break;
            case "recovery":
                s.App.ShowRecoveryNotice( 2, "copies" );

                break;
            default:
                var identity = new FileIdentity( 1, 20, 1, 0, 10, 1 );
                DamagedSessionCopies copies = new( "/state/drawing.wayscriber",
                    [new( "/state/drawing.wayscriber.damaged-0123456789abcdef0123456789abcdef", identity )] );
                s.App.ConfigureSessions( new( "drawing", FileOperationsAvailable: true ) { DamagedCopies = copies } );

                break;
        }
    }
}
