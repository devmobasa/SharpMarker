using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchDiscoveryTests
{
    [Theory]
    [InlineData( false, false, "Pinch with two fingers to zoom." )]
    [InlineData( false, true, "Pinch with two fingers to zoom. Tap with two fingers to undo." )]
    [InlineData( true, false, "双指捏合可缩放。" )]
    [InlineData( true, true, "双指捏合可缩放。 双指轻点可撤销。" )]
    public void FirstPublishedFingerStrokeOffersTheTipOnceAndPersistsIt( bool chinese, bool undo, string expected )
    {
        var touch = Start( undo: undo, chinese: chinese );
        touch.Scenario.Press( 100, 400 ).Move( 180, 450 ).Release( );
        Assert.Null( Tip( touch ) );
        Stroke( touch );
        Assert.Equal( expected, Tip( touch ) );
        var saved = touch.Scenario.Effects.OfType<SaveOnboarding>( ).Last( ).Document;
        Assert.Equal( 1, saved.Discovery.Counts[DiscoveryTip.TouchGestures] );
        touch.Scenario.Advance( 9000 );
        Stroke( touch );
        Assert.Null( Tip( touch ) );
        touch.App.Suspend( );
        touch.App.BeginOnboardingShowing( );
        Stroke( touch );
        Assert.Null( Tip( touch ) );

        var restarted = Start( progress: saved );
        Stroke( restarted );
        Assert.Null( Tip( restarted ) );
    }

    [Fact]
    public void TurningGesturesOffDismissesTheVisibleTipWithoutLearningOrRepeatingIt( )
    {
        var touch = Start( );
        Stroke( touch );
        Assert.NotNull( Tip( touch ) );

        var config = touch.App.State.Config;
        var disabled = config with { Touch = config.Touch with { Gestures = false } };

        touch.Scenario.Effects.AddRange( touch.App.ApplyConfiguration( disabled ).Effects );
        Assert.Null( Tip( touch ) );

        var saved = touch.Scenario.Effects.OfType<SaveOnboarding>( ).Last( ).Document;
        Assert.Equal( 1, saved.Discovery.Counts[DiscoveryTip.TouchGestures] );
        Assert.DoesNotContain( DiscoveryTip.TouchGestures, saved.Discovery.Learned );

        touch.Scenario.Effects.AddRange( touch.App.ApplyConfiguration( config ).Effects );
        Assert.Null( Tip( touch ) );
        Stroke( touch );
        Assert.Null( Tip( touch ) );

        var restarted = Start( progress: saved );
        Stroke( restarted );
        Assert.Null( Tip( restarted ) );
    }

    [Fact]
    public void UsingAGestureDismissesAnAlreadyShownTouchTip( )
    {
        var touch = Start( );
        Stroke( touch );
        Assert.NotNull( Tip( touch ) );
        touch.Join( );
        touch.Move( 280, 520 );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );
        Assert.Null( Tip( touch ) );
        touch.Scenario.Advance( 9000 );
        Stroke( touch );
        Assert.Null( Tip( touch ) );
    }

    [Fact]
    public void GesturesOffAndCanceledFingerPreviewsNeverOfferTheTip( )
    {
        var off = Start( gestures: false );
        Stroke( off );
        Assert.Single( off.Scenario.Scene.Shapes );
        Assert.Null( Tip( off ) );

        var canceled = Start( );
        canceled.Down( 1, 300 );
        canceled.MoveOne( 1, 350, 350, 70 );
        canceled.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        Assert.Empty( canceled.Scenario.Scene.Shapes );
        Assert.Null( Tip( canceled ) );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void ViewGesturesAndTapsLearnTheTipEvenBeforeProgressArrives( bool tap, bool beforeLoad )
    {
        var touch = Start( configure: !beforeLoad );
        touch.Join( );
        if ( !tap )
        {
            touch.Move( 280, 520 );
        }

        touch.Up( 1, tap ? 300 : 280 );
        touch.Up( 2, tap ? 500 : 520 );
        if ( beforeLoad )
        {
            Configure( touch, null );
        }

        touch.Scenario.Advance( 9000 );
        Stroke( touch );
        Assert.Null( Tip( touch ) );
        Assert.Contains( DiscoveryTip.TouchGestures, touch.Scenario.Effects.OfType<SaveOnboarding>( ).Last( ).Document.Discovery.Learned );
    }

    [Theory]
    [InlineData( "presenter" )]
    [InlineData( "focus" )]
    [InlineData( "tour" )]
    [InlineData( "hints" )]
    public void ExistingGuidanceGatesDeferTheTouchTip( string gate )
    {
        var touch = Start( );
        switch ( gate )
        {
            case "presenter":
                touch.Scenario.Command( CommandNames.TogglePresenterMode );

                break;
            case "focus":
                touch.Scenario.Command( CommandNames.ToggleFocusMode );

                break;
            case "tour":
                touch.Scenario.Command( CommandNames.ReplayTour );

                break;
            default:
                var config = touch.App.State.Config;
                touch.App.ApplyConfiguration( config with { Overlay = config.Overlay with { OnboardingHints = false } } );

                break;
        }

        Stroke( touch );
        Assert.Single( touch.Scenario.Scene.Shapes.OfType<StrokeShape>( ) );
        Assert.Null( Tip( touch ) );
    }

    private static TouchViewDriver Start( bool gestures = true, bool undo = true, bool chinese = false,
        bool configure = true, OnboardingDocument? progress = null )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Keep },
            Ui = new( ) { ReducedMotion = ReducedMotion.On }
        };

        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var touch = new TouchViewDriver( config: config, options: new( gestures, TwoFingerTapUndo: undo ), uiText: text );
        if ( configure )
        {
            Configure( touch, progress );
        }

        return touch;
    }

    private static void Configure( TouchViewDriver touch, OnboardingDocument? progress )
    {
        var document = progress ?? new( )
        {
            Tour = TourProgress.Completed,
            Discovery = new( ) { Learned = [.. Enum.GetValues<DiscoveryTip>( ).Where( tip => tip != DiscoveryTip.TouchGestures )] }
        };
        touch.Scenario.Effects.AddRange( touch.App.ConfigureOnboarding( document ).Effects );
    }

    private static void Stroke( TouchViewDriver touch )
    {
        touch.Down( 1, 300, 500 );
        touch.MoveOne( 1, 380, 550, 100 );
        touch.Up( 1, 380, 550 );
    }

    private static string? Tip( TouchViewDriver touch ) => touch.App
        .Build( )
        .Where( node => node.Key.Owner == "shortcut-tip:label" )
        .Select( node => Assert.IsType<WidgetVisual>( node.Payload ).Label )
        .SingleOrDefault( );
}
