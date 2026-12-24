using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Fact]
    public void AQuestionPausesPracticeAndKeepsTheOriginalDrawingForPersistence( )
    {
        var s = Scenario.Start( );
        s.Press( 240, 220 ).Move( 290, 240 ).Release( );
        var drawing = s.Session;
        s.App.BeginOnboardingShowing( );
        s.Command( CommandNames.ReplayTour );
        Assert.Same( drawing.Document, s.App.DrawingBeforeTour!.Document );

        var question = Open( s, QuestionTarget.Screen );

        Assert.Null( s.App.DrawingBeforeTour );
        Assert.Empty( s.Scene.Shapes );
        Assert.Same( drawing.Document, s.App.PersistenceSnapshot.Document );

        s.App.EndScreenQuestion( question );

        Assert.Same( drawing.Document, s.App.PersistenceSnapshot.Document );
        Assert.Same( drawing.Document, s.App.DrawingBeforeTour!.Document );
    }

    [Fact]
    public void AnArmedOneStrokeRefusesAQuestionAndIsConsumedByTheNextStroke( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.App.DirectCapture = true;
        s.Command( CommandNames.PassthroughDrawStroke );

        var armed = s.App.State.Drawing;
        Assert.Equal( DrawRequest.OneStroke, armed.Requested );

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );
        var kept = s.App.State.Drawing;
        s.Press( 240, 220 ).Move( 290, 240 ).Release( );

        Assert.Null( question );
        Assert.Equal( armed, kept );
        Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AQuestionIsRefusedUntilTheDrawingKeyIsReleased( bool chinese )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: ui );
        s.App.PassthroughSupported = true;
        s.App.DirectCapture = true;

        var (_, generation) = s.App.HoldDrawing( );
        var held = Assert.IsType<long>( generation );
        s.Send( new FocusChanged( s.TickAfter( 0 ).Timestamp, Keyboard: true, Pointer: false, Gained: true ) );
        var drawing = s.App.State.Drawing;
        Assert.Equal( DrawRequest.Held, drawing.Requested );
        Assert.False( s.App.PassingThrough );

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );

        Assert.Null( question );
        Assert.Equal( drawing, s.App.State.Drawing );
        Assert.Equal( ui.AppNotices.OperationBusy, s.App.State.Notices.Text );
        Assert.False( s.App.PassingThrough );

        s.App.ReleaseDrawing( held );

        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
        Assert.NotNull( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AQuestionRestoresPassthroughAndTheToolAndPointerItWillReturnTo( bool sticky )
    {
        var config = new AppConfig { Passthrough = new( ) { DrawTool = PassthroughDrawTool.Pen } };
        var s = Scenario.Start( config );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.ToggleSpotlight )
            .Command( CommandNames.TogglePassthrough );

        if ( sticky )
        {
            s.Command( CommandNames.PassthroughDrawToggle );
        }

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.True( s.App.Passthrough );
        Assert.Equal( !sticky, s.App.PassingThrough );

        var question = Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterLineMode ).Key( TestKeys.Escape );
        s.App.EndScreenQuestion( question );

        Assert.IsType<QuestionResult.Cancel>( question.Result );
        Assert.True( s.App.Passthrough );
        Assert.Equal( !sticky, s.App.PassingThrough );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );

        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
    }

    [Fact]
    public void AQuestionDefersDiscoveryUntilTheDrawingReturns( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        var progress = new DiscoveryProgress
        {
            Sessions = 2,
            Learned = [.. Enum.GetValues<DiscoveryTip>( ).Where( tip => tip != DiscoveryTip.Help )]
        };

        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed, Discovery = progress }, showing: false );
        var question = Open( s, QuestionTarget.Screen );

        s.Effects.AddRange( s.App.BeginOnboardingShowing( ).Effects );

        Assert.Null( question.Result );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "shortcut-tip:label" );
        Assert.Equal( 0, OnboardingTests.Saved( s ).Discovery.Counts.GetValueOrDefault( DiscoveryTip.Help ) );

        s.Effects.AddRange( s.App.EndScreenQuestion( question ).Effects );

        Assert.Single( s.App.Build( ), node => node.Key.Owner == "shortcut-tip:label" );
        Assert.Equal( 1, OnboardingTests.Saved( s ).Discovery.Counts[DiscoveryTip.Help] );
    }
}
