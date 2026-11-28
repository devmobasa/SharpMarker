using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchTapNoticeTests
{
    [Theory]
    [InlineData( false, false, "Undo" )]
    [InlineData( false, true, "Redo" )]
    [InlineData( true, false, "撤销" )]
    [InlineData( true, true, "重做" )]
    public void SuccessfulTapsTellOnlyTheLocalizedCommandCaption( bool chinese, bool redo, string expected )
    {
        var touch = new TouchViewDriver( options: new( true, ThreeFingerTapRedo: true ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        touch.Scenario.Press( 100, 400 ).Move( 180, 450 ).Release( );
        if ( redo )
        {
            touch.Scenario.Command( CommandNames.Undo );
        }

        Tap( touch, redo );

        Assert.Equal( redo ? 1 : 0, touch.Scenario.Scene.Shapes.Length );
        Assert.Equal( expected, touch.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void RefusedTapsKeepTheExistingRefusal( bool chinese, bool redo )
    {
        var touch = new TouchViewDriver( options: new( true, ThreeFingerTapRedo: true ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        var expected = touch.App.Availability( redo ? CommandNames.Redo : CommandNames.Undo ).Text;
        Tap( touch, redo );

        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.Equal( expected, touch.App.State.Notices.Text );
    }

    private static void Tap( TouchViewDriver touch, bool redo )
    {
        touch.Join( );
        if ( redo )
        {
            touch.Down( 3, 600 );
        }

        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        if ( redo )
        {
            touch.Up( 3, 600 );
        }
    }
}
