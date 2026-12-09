using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Theory]
    [InlineData( "toolbar-popup:save" )]
    [InlineData( "toolbar-popup:restore" )]
    public void SessionMenuClicksCannotChangeSavingOrRestoringDuringAQuestion( string option )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Scale = 1 } }, size: new( 1920, 1080 ) );
        var before = s.App.State.Config.Session;
        Open( s, QuestionTarget.Screen );
        ClickQuestionWidget( s, "toolbar:overflow" );
        ClickQuestionWidget( s, "toolbar-popup:session" );

        ClickQuestionWidget( s, option );

        Assert.Equal( before, s.App.State.Config.Session );
        Assert.Equal( s.App.UiText.Capture.QuestionFinishFirst, s.App.State.Notices.Text );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    public void PenFeelPopoverClicksCannotChangeDrawingSettingsDuringAQuestion( int section )
    {
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Scale = 1 } }, size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleShapePen );

        var drawing = s.App.State.Config.Drawing;
        var smoothing = s.Session.Tools.SmoothingPasses;
        Open( s, QuestionTarget.Screen );
        ClickQuestionWidget( s, "toolbar:pen-feel" );
        var feel = Assert.IsType<PenFeelVisual>( Assert.Single( s.App.Build( ), node => node.Payload is PenFeelVisual ).Payload );
        var stop = PenFeelLayout.Stop( feel.Panel, section ).Center;

        s.Press( stop.X, stop.Y ).Release( );

        Assert.Equal( drawing, s.App.State.Config.Drawing );
        Assert.Equal( smoothing, s.Session.Tools.SmoothingPasses );
        Assert.Equal( s.App.UiText.Capture.QuestionFinishFirst, s.App.State.Notices.Text );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration );
    }

    private static void ClickQuestionWidget( Scenario s, string owner )
    {
        var point = Assert.Single( s.App.Build( ), node => node.Key.Owner == owner ).Bounds.Center;

        s.Press( point.X, point.Y ).Release( );
    }
}
