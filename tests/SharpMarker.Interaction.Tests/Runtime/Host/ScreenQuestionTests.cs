using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    private static readonly AssetId Desktop = new( new string( 'e', 64 ) );

    [Fact]
    public void AQuestionLeavesAHeldStrokeOnTheRealCanvas( )
    {
        var s = Scenario
            .Start( )
            .Press( 240, 220 )
            .Move( 290, 240 );

        s.App.DirectCapture = true;

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );
        s.Release( );

        Assert.Null( question );
        Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void AQuestionLeavesAPolygonDraftOnTheRealCanvas( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Press( 400, 250 )
            .Release( )
            .Press( 350, 350 )
            .Release( );

        s.App.DirectCapture = true;

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );
        s.Key( TestKeys.Enter );

        Assert.Null( question );
        Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void AQuestionLeavesAPendingBlurOnTheRealCanvas( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 220, 200 )
            .Move( 320, 260 )
            .Release( );

        s.App.DirectCapture = true;
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );
        s.Complete( capture, new FrozenCaptured( capture.Scene, new( Desktop, true ), new byte[] { 1 } ) );

        Assert.Null( question );
        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) ).Mode );
    }

    [Theory]
    [InlineData( false, "Finish text, notes, or polygons. Enter sends. Esc cancels.", "Send includes original pixels under all marks." )]
    [InlineData( true, "先完成文字、便签或多边形。按 Enter 提交，按 Esc 取消。", "提交会包含所有标记下方的原始像素。" )]
    public void TheCardShowsTheQuestionInstructionsAndOriginalPixelsNotice( bool chinese, string instructions, string disclosure )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: text );
        Open( s, QuestionTarget.Screen );

        var nodes = s.App.Build( );

        Assert.Contains( nodes, node => node.Payload is WidgetVisual { Label: "Which button?" } );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label == instructions );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual visual && visual.Label == disclosure );
    }

    [Theory]
    [InlineData( 179, 220, false )]
    [InlineData( 190, 131, true )]
    public void TheQuestionRequiresRoomForTheWarningAndControls( int width, int height, bool chinese )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( size: new( width, height ), uiText: ui );
        s.App.DirectCapture = true;

        var question = s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli );

        Assert.Null( question );
        Assert.Equal( chinese ? "屏幕空间不足，无法显示标注卡片。" : "The display is too small to show the question card.", s.App.State.Notices.Text );
    }

    [Fact]
    public void CommittingTextAndPressingEscapeInASecondEditorDoNotSendOrCancelQuestion( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterTextMode )
            .Press( 240, 220 )
            .Release( )
            .Text( "Label" )
            .Key( TestKeys.Enter );

        Assert.Null( question.Result );

        s.Command( CommandNames.EnterTextMode )
            .Press( 320, 220 )
            .Release( )
            .Text( "Second label" );
        Assert.True( s.App.Router.AcceptsText );

        s.Key( TestKeys.Escape );

        Assert.Null( question.Result );

        s.Key( TestKeys.Enter );

        Assert.IsType<QuestionResult.Send>( question.Result );
    }

    [Fact]
    public void EnterAndEscapeKeepTheirExistingMeaningInANote( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterStickyNoteMode )
            .Press( 240, 220 )
            .Release( )
            .Text( "Note" )
            .Key( TestKeys.Enter );

        Assert.Null( question.Result );

        s.Command( CommandNames.EnterStickyNoteMode )
            .Press( 620, 220 )
            .Release( )
            .Text( "Second note" );
        Assert.True( s.App.Router.AcceptsText );

        s.Key( TestKeys.Escape );

        Assert.Null( question.Result );
    }

    [Fact]
    public void EnterFinishesThePolygonAndOnlyAFreshPressSendsIt( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );
        s
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Press( 400, 250 )
            .Release( )
            .Press( 350, 350 )
            .Release( );

        s.Key( TestKeys.Enter );
        s.Key( TestKeys.Enter, repeat: true );

        Assert.Null( question.Result );
        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );

        s.Key( TestKeys.Enter, pressed: false );
        s.Key( TestKeys.Enter );

        var sent = Assert.IsType<QuestionResult.Send>( question.Result );
        Assert.Equal( polygon, Assert.Single( sent.Snapshot.Document.Active.Shapes ) );
    }

    [Fact]
    public void DrawingOnTheQuestionLeavesThePreviousBoardAndItsModeIntact( )
    {
        var s = Scenario.Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ToggleFocusMode );
        var before = s.App.PersistenceSnapshot;
        var question = Open( s, QuestionTarget.Screen );

        s.Press( 240, 220 ).Move( 290, 240 ).Release( );
        Assert.Single( s.Scene.Shapes );
        Assert.Same( before, s.App.PersistenceSnapshot );

        s.Key( TestKeys.Escape );
        Assert.IsType<QuestionResult.Cancel>( question.Result );
        s.App.EndScreenQuestion( question );

        Assert.Same( before, s.App.PersistenceSnapshot );
        Assert.Equal( ChromeMode.Focus, s.App.State.ChromeMode );
    }

    [Fact]
    public void CancelingAQuestionAndHidingKeepTheSavedTourStepAndGoals( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        var before = new OnboardingDocument { Goals = ["Undo"] };
        s.App.ConfigureOnboarding( before );
        var question = Open( s, QuestionTarget.Screen );
        s.Effects.Clear( );

        s
            .Press( 300, 500 )
            .Move( 400, 530 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        s.Key( TestKeys.Escape );
        var closed = s.App.EndScreenQuestion( question );
        var hidden = s.App.Suspend( countTourHide: false );

        Assert.DoesNotContain( s.Effects, TourProgressChanged );
        Assert.DoesNotContain( closed.Effects, TourProgressChanged );
        Assert.DoesNotContain( hidden.Effects, TourProgressChanged );

        bool TourProgressChanged( Effect effect ) => effect is SaveOnboarding { Document: var saved } &&
            (saved.Step != before.Step || !saved.Goals.SequenceEqual( before.Goals ));
    }

    [Fact]
    public void CancelingAQuestionRestoresTheSelectionAndPrimaryShape( )
    {
        var s = Scenario
            .Start( )
            .Press( 240, 220 )
            .Move( 290, 240 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var selected = Assert.Single( s.App.State.Selection );
        var question = Open( s, QuestionTarget.Screen );

        s.Command( CommandNames.EnterPenMode );
        s.Key( TestKeys.Escape );
        s.App.EndScreenQuestion( question );

        Assert.Equal( selected, Assert.Single( s.App.State.Selection ) );
        Assert.Equal( selected, s.App.State.Primary );
    }

    [Fact]
    public void CancelingAQuestionRearmsTheStickyNoteTool( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterStickyNoteMode );

        Assert.True( s.App.State.StickyNoteArmed );

        var question = Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterPenMode );
        s.Key( TestKeys.Escape );
        s.App.EndScreenQuestion( question );

        Assert.True( s.App.State.StickyNoteArmed );
    }

    [Fact]
    public void PresenterResumesItsTimerFromTheReadingBeforeTheQuestion( )
    {
        var config = new AppConfig { Overlay = new( ) { TimerStartsWithPresenter = true, TimerMinutes = 10 } };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.TogglePresenterMode )
            .Advance( 20_000 );

        var question = Open( s, QuestionTarget.Screen );
        s.Advance( 5_000 );
        s.Key( TestKeys.Escape );
        s.App.EndScreenQuestion( question );

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.Equal( "09:40", TimerLabel( s ) );

        s.Advance( 1_000 );

        Assert.Equal( "09:39", TimerLabel( s ) );
    }

    private static string TimerLabel( Scenario s )
    {
        var node = Assert.Single( s.App.Build( ), node => node.Payload is TimerVisual );

        return Assert.IsType<TimerVisual>( node.Payload ).Label;
    }

    [Fact]
    public void TogglingFreezeKeepsTheQuestionOnItsOriginalScreenshot( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );

        s.Command( CommandNames.ToggleFreeze ).Key( TestKeys.Enter );

        Assert.Equal( Desktop, Assert.IsType<QuestionResult.Send>( question.Result ).View.Frozen?.Asset );
    }

    [Fact]
    public void ResettingZoomKeepsTheFrozenScreenTheUserIsMarking( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );

        s.Command( CommandNames.ZoomIn ).Command( CommandNames.ResetZoom ).Key( TestKeys.Enter );

        Assert.Equal( Desktop, Assert.IsType<QuestionResult.Send>( question.Result ).View.Frozen?.Asset );
    }

    [Fact]
    public void AQuestionKeepsTheSharedCanvasAnchorWhenTheToolbarIsOnAnotherDisplay( )
    {
        var s = Scenario.Start( );
        var anchor = new Point2( 0, 0 );
        var toolbar = new Point2( 800, 0 );
        s.App.ConfigureOutputs( "Second display", 2, views: 2 );
        s.App.AnchorCanvas( anchor );

        var question = Open( s, QuestionTarget.Screen );
        s.App.AnchorCanvas( toolbar );
        s.Key( TestKeys.Enter );

        var answer = Assert.IsType<QuestionResult.Send>( question.Result );
        Assert.Equal( anchor, answer.Snapshot.CanvasAnchor );
    }

    [Fact]
    public void ABlurOnATwoDisplayQuestionUsesTheOriginalPixelsImmediately( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "First display", 2, views: 2 );
        var question = Open( s, QuestionTarget.Screen );

        s
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 220, 200 )
            .Move( 320, 260 )
            .Release( );

        var shapesBeforeAnyRecapture = s.Scene.Shapes;
        var recaptures = s.Effects
            .OfType<CaptureBackground>( )
            .ToArray( );

        var changedDesktop = new AssetId( new string( 'f', 64 ) );
        foreach ( var recapture in recaptures )
        {
            s.Complete( recapture, new FrozenCaptured( recapture.Scene, new( changedDesktop, true ), new byte[] { 2 } ) );
        }

        s.Key( TestKeys.Enter );

        var answer = Assert.IsType<QuestionResult.Send>( question.Result );
        Assert.Equal( Desktop, answer.View.Frozen?.Asset );
        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( shapesBeforeAnyRecapture ) ).Mode );
        Assert.Empty( recaptures );
    }

    [Fact]
    public void SendingAMarkToTheBackKeepsItsOriginalDrawingOrder( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Screen );
        s
            .Press( 240, 220 )
            .Move( 290, 240 )
            .Release( )
            .Press( 380, 300 )
            .Move( 445, 300 )
            .Release( );

        var first = s.Scene.Shapes[0].Id;
        var second = s.Scene.Shapes[1].Id;

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 420, 300 )
            .Release( )
            .Command( CommandNames.SendSelectionToBack )
            .Key( TestKeys.Enter );

        var sent = Assert.IsType<QuestionResult.Send>( question.Result );
        Assert.Equal( second, sent.Snapshot.Document.Active.Shapes[0].Id );
        Assert.Equal( [first, second], sent.DrawingOrder );
    }

    [Theory]
    [InlineData( CommandNames.ToggleBlackboard )]
    [InlineData( CommandNames.NewScene )]
    [InlineData( CommandNames.ImportImageScene )]
    public void RefusingSceneChangesKeepsTheOriginalFreezeAndZoom( string command )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Desktop, true ), new byte[] { 1 } ) );
        s.Command( CommandNames.ZoomIn );
        var before = s.App.State.Viewport;
        Assert.Equal( Desktop, before.Frozen?.Asset );
        Assert.True( before.Zoom > 1 );

        var saved = s.App.PersistenceSnapshot;
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );

        var refused = s.App.Execute( command );

        Assert.NotNull( refused.Refusal );
        Assert.Null( question.Result );
        Assert.DoesNotContain( refused.Effects, effect => effect is ClearFrozenAsset or OpenFileDialog );
        s.Key( TestKeys.Escape );
        Assert.IsType<QuestionResult.Cancel>( question.Result );
        s.App.EndScreenQuestion( question );

        Assert.Same( saved, s.App.PersistenceSnapshot );
        Assert.Equal( before, s.App.State.Viewport );
    }

    [Fact]
    public void TheRegionPickerHandsItsFrozenPixelsToTheQuestionUntilItEnds( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Region );

        s.Press( 100, 120 ).Move( 300, 320 ).Release( ).Key( TestKeys.Enter );

        var answer = Assert.IsType<QuestionResult.Send>( question.Result );
        Assert.Equal( new Rect2( 100, 120, 300, 320 ), answer.Region );
        Assert.Equal( Desktop, answer.View.Frozen?.Asset );
        s.App.EndScreenQuestion( question );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void WindowTargetOnlyAcceptsAListedWindow( )
    {
        var s = Scenario.Start( );
        var question = Open( s, QuestionTarget.Window );
        var effect = Assert.Single( question.Opening.Effects.OfType<ListWindows>( ) );
        s.App.ShowPickerWindows( effect.Picker, [new( new Rect2( 100, 120, 400, 430 ), new( 300, 310 ) )] );

        s.Press( 30, 40 ).Move( 550, 410 ).Release( );
        Assert.Null( question.Result );

        s.Press( 180, 190 ).Release( ).Key( TestKeys.Enter );

        Assert.Equal( new Rect2( 100, 120, 400, 430 ), Assert.IsType<QuestionResult.Send>( question.Result ).Region );
    }

    private static ScreenQuestion Open( Scenario s, QuestionTarget target )
    {
        s.App.DirectCapture = true;
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", target, ExternalCommandOrigin.Cli ) );
        var capture = Assert.Single( question.Opening.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Desktop, true ), new byte[] { 1 } ) );

        return question;
    }
}
