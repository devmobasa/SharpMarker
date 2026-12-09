using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Fact]
    public void ZoomAndResetLeaveTheQuestionsVerifiedCapturePending( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );
        var original = Assert.Single( question.Opening.Effects.OfType<CaptureBackground>( ) );

        var zoom = s.App.Execute( CommandNames.ZoomIn );
        var reset = s.App.Execute( CommandNames.ResetZoom );
        s.Move( 240, 220 ).Scroll( 1, Modifiers.Ctrl );

        Assert.True( original.RequireVerified );
        Assert.NotNull( zoom.Refusal );
        Assert.NotNull( reset.Refusal );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.DoesNotContain( s.Effects, effect => effect is CaptureBackground or CancelOperation or ClearFrozenAsset );

        s.Complete( original, new FrozenCaptured( original.Scene, new( Desktop, true ), new byte[] { 1 } ) );
        s.Key( TestKeys.Enter );

        Assert.Equal( Desktop, Assert.IsType<QuestionResult.Send>( question.Result ).View.Frozen?.Asset );
    }

    [Fact]
    public void AQuestionEndsWhenItsVerifiedCaptureExpires( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );
        var original = Assert.Single( question.Opening.Effects.OfType<CaptureBackground>( ) );
        var deadline = Assert.IsType<TimeSpan>( OperationSpecs.For( OperationSlot.ZoomFreeze ).Deadline );

        s.Advance( ( int ) deadline.TotalMilliseconds + 1 );

        Assert.IsType<QuestionResult.Unavailable>( question.Result );
        Assert.Contains( s.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == original.Operation );
    }

    [Theory]
    [InlineData( CommandNames.TogglePassthrough )]
    [InlineData( CommandNames.PeekBoards )]
    [InlineData( CommandNames.OpenCommandPalette )]
    [InlineData( CommandNames.SaveSession )]
    [InlineData( CommandNames.PasteShapes )]
    public void AQuestionRefusesCommandsOutsideMarking( string command )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );

        var result = s.App.Execute( command );

        Assert.Null( question.Result );
        Assert.NotNull( result.Refusal );
        Assert.Equal( s.App.UiText.Capture.QuestionFinishFirst, s.App.State.Notices.Text );
    }
}
