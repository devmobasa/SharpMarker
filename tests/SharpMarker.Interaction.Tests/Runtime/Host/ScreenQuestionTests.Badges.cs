using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ScreenQuestionTests
{
    [Theory]
    [InlineData( MouseButton.Left )]
    [InlineData( MouseButton.Right )]
    public void ClickingABadgeOpensTheMarkMenuWithoutDrawing( MouseButton button )
    {
        var s = Scenario.Start( );
        var point = DrawMarkAndFindBadge( s );
        var mark = Assert.Single( s.Scene.Shapes );

        s.Press( point.X, point.Y, button: button );

        Assert.Equal( ScreenQuestion.Surface, s.App.Router.Captured );
        Assert.False( s.App.State.HasPreview );
        Assert.DoesNotContain( s.App.Build( ), IsMarkMenuRow );

        s.Release( button: button );

        Assert.Contains( s.App.Build( ), IsMarkMenuRow );
        Assert.Same( mark, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( mark.Id, s.App.State.Primary );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DraggingFromABadgeDoesNothingEvenWhenThePointerReturns( bool returnToBadge )
    {
        var s = Scenario.Start( );
        var point = DrawMarkAndFindBadge( s );
        var scene = s.Scene;
        var undo = s.UndoCount;

        s.Press( point.X, point.Y ).Move( point.X + 60, point.Y + 40 );
        Assert.False( s.App.State.HasPreview );

        if ( returnToBadge )
        {
            s.Move( point.X, point.Y );
        }

        s.Release( );

        Assert.DoesNotContain( s.App.Build( ), IsMarkMenuRow );
        Assert.Same( scene, s.Scene );
        Assert.Equal( undo, s.UndoCount );
    }

    private static Point2 DrawMarkAndFindBadge( Scenario s )
    {
        Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterRectangleMode ).Press( 300, 220 ).Move( 400, 320 ).Release( );
        var node = Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual );
        var layout = Assert.IsType<QuestionMarksVisual>( node.Payload );

        return layout.ToScreen.Transform( Assert.Single( layout.Badges ).Bounds ).Center;
    }

    private static bool IsMarkMenuRow( DisplayNode node ) => node.Payload is WidgetVisual { Label: "Add note…" };
}
