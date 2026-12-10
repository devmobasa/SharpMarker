using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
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

    [Theory]
    [InlineData( false, "Click for note, order and number" )]
    [InlineData( true, "点击可添加备注、调整顺序和编号" )]
    public void HoverShowsTheHandAndTooltipAndExpandsTheBadgeUntilThePointerLeaves( bool chinese, string hint )
    {
        var s = Scenario.Start( uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        var point = DrawMarkAndFindBadge( s );
        var original = BadgeLayout( s );

        s.Move( point.X, point.Y );

        Assert.Equal( "pointer", s.Effects.OfType<SetCursor>( ).Last( ).Shape );
        Assert.Equal( 0, BadgeLayout( s ).HoveredBadgeIndex );
        Assert.Same( original.Badges, BadgeLayout( s ).Badges );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKinds.Tooltip } tip && tip.Label == hint );

        s.Move( point.X + 80, point.Y + 40 );

        Assert.Equal( "crosshair", s.Effects.OfType<SetCursor>( ).Last( ).Shape );
        Assert.Same( original, BadgeLayout( s ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKinds.Tooltip } tip && tip.Label == hint );
    }

    [Fact]
    public void StableBadgeHoverAddsNoManagedAllocationsToRoutingOrSurfaceBuild( )
    {
        var s = Scenario.Start( );
        var point = DrawMarkAndFindBadge( s );
        var motion = s.MotionTo( new( point.X + 1, point.Y ) );
        var surface = Assert.Single( s.App.State.Surfaces.Items, item => item.Id == ScreenQuestion.Surface );
        var stack = new SurfaceStack( );
        stack.Push( surface );
        var router = new InputRouter( stack );
        router.Route( motion );

        var builder = new DisplayListBuilder { ChromeLanguage = s.App.UiText.Language };
        var layout = new LayoutContext( s.App.State.Viewport.Size );

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) =>
        {
            router.Route( motion );
            builder.Clear( );
            surface.Build( builder, layout );
        } );

        Assert.Equal( 0, bytes );
    }

    private static Point2 DrawMarkAndFindBadge( Scenario s )
    {
        Open( s, QuestionTarget.Screen );
        s.Command( CommandNames.EnterRectangleMode ).Press( 300, 220 ).Move( 400, 320 ).Release( );
        var layout = BadgeLayout( s );

        return layout.ToScreen.Transform( Assert.Single( layout.Badges ).Bounds ).Center;
    }

    private static QuestionMarksVisual BadgeLayout( Scenario s ) =>
        Assert.IsType<QuestionMarksVisual>( Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual ).Payload );

    private static bool IsMarkMenuRow( DisplayNode node ) => node.Payload is WidgetVisual { Label: "Add note…" };
}
