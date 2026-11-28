using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RadialMenuTests
{
    /// <summary>A point on the menu around (400, 300), in degrees clockwise from straight up.</summary>
    private static Point2 At( float degrees, float radius ) => RadialMenuLayout.At( Center, degrees * MathF.PI / 180, radius );

    private static Scenario Open( string tool = "enter_pen_mode" )
    {
        var s = Scenario
            .Start( )
            .Command( tool )
            .Move( Center.X, Center.Y )
            .Command( CommandNames.ToggleRadialMenu );

        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );

        return s;
    }

    private static RadialMenuVisual? Visual( Scenario s ) =>
        s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<RadialMenuVisual>( )
            .SingleOrDefault( );

    private static Scenario Click( Scenario s, Point2 point ) => s
        .Press( point.X, point.Y )
        .Release( );

    [Fact]
    public void TheCommandOpensItAroundThePointerAtOnceAndClosesIt( )
    {
        var s = Open( );
        var visual = Visual( s );

        Assert.NotNull( visual );
        Assert.Equal( Center, visual.Center );
        Assert.Equal( ["Pen", "Highlighter", "Shapes", "Arrow", "Select", "Notes", "Text", "Eraser"], visual.Tools.Select( tool => tool.Label ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is VeilVisual && node.Bounds == new Rect2( 0, 0, 800, 600 ) );
        s.Command( CommandNames.ToggleRadialMenu );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void TheCommandWaitsForAStrokeThatHasThePointer( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterPenMode )
            .Press( 100, 100 )
            .Move( 150, 150 )
            .Command( CommandNames.ToggleRadialMenu );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        s
            .Move( 200, 200 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( "radial-menu", s
            .Command( CommandNames.ToggleRadialMenu )
            .Surfaces.Last( ) );
    }

    [Fact]
    public void ItStaysWhollyOnTheOutputAndShrinksToFitASmallOne( )
    {
        var corner = Scenario
            .Start( )
            .Move( 5, 590 )
            .Command( CommandNames.ToggleRadialMenu );

        Assert.Equal( new Point2( RadialMenuLayout.Margin, 600 - RadialMenuLayout.Margin ), Visual( corner )!.Center );
        Assert.Equal( 1, Visual( corner )!.Scale );

        var small = Scenario
            .Start( size: new( 300, 500 ) )
            .Command( CommandNames.EnterPenMode )
            .Move( 20, 20 )
            .Command( CommandNames.ToggleRadialMenu );

        var visual = Visual( small )!;
        var reach = RadialMenuLayout.Margin * visual.Scale;
        Assert.Equal( 300 / (2 * RadialMenuLayout.Margin), visual.Scale, 4 );
        Assert.Equal( new Point2( 150, reach ), visual.Center );
        Assert.True( visual.Center.X - reach >= 0 && visual.Center.X + reach <= 300 && visual.Center.Y - reach >= 0 );

        // The shrunk gauge answers the pointer near its far end, at the output's edge, and a tool on the shrunk ring picks it.
        var end = RadialMenuLayout.At( visual.Center, RadialMenuLayout.SizeAngle( 0.95f ), SizeRing * visual.Scale );
        small
            .Press( end.X, end.Y )
            .Release( );

        Assert.True( Visual( small )!.Size!.Fraction > 0.9f, $"Fraction {Visual( small )!.Size!.Fraction}" );
        var text = RadialMenuLayout.At( visual.Center, 1.5f * MathF.PI, ToolRing * visual.Scale );
        small
            .Press( text.X, text.Y )
            .Release( );

        Assert.Equal( Tool.Text, small.Session.Tools.CurrentTool );
        Assert.Empty( small.Scene.Shapes );
    }

    [Theory]
    [InlineData( 45, Tool.Highlighter )]
    [InlineData( 135, Tool.Arrow )]
    [InlineData( 180, Tool.Select )]
    [InlineData( 270, Tool.Text )]
    [InlineData( 315, Tool.Eraser )]
    public void AClickOnAToolChoosesItClosesAndDrawsNothing( float degrees, Tool tool )
    {
        var s = Click( Open( ), At( degrees, ToolRing ) );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void HoverOpensAGroupAndAClickOnOneOfItsToolsChoosesIt( )
    {
        var s = Open( )
            .Move( At( 90, ToolRing )
                .X, At( 90, ToolRing )
                .Y );

        var visual = Visual( s )!;

        Assert.Equal( 2, visual.Expanded );
        Assert.Equal( ["Line", "Rectangle", "Ellipse", "Polygon", "Shape Pen", "Redaction"], visual.Children.Select( child => child.Label ) );
        var rectangle = At( 54, ChildRing );
        s.Move( rectangle.X, rectangle.Y );
        Assert.True( Visual( s )!.Children[1].Hovered );
        Click( s, rectangle );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void AClickOnAGroupOpensItAndKeepsTheMenu( )
    {
        var s = Click( Open( ), At( 225, ToolRing ) );

        Assert.Equal( 5, Visual( s )!.Expanded );
        Click( s, At( 237, ChildRing ) );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.True( s.App.State.StickyNoteArmed );
    }

    [Fact]
    public void AGroupClosesWhenThePointerLeavesItsBands( )
    {
        var s = Open( )
            .Move( At( 90, ToolRing )
                .X, At( 90, ToolRing )
                .Y );

        var between = At( 200, ChildRing );
        s.Move( between.X, between.Y );
        Assert.Equal( 2, Visual( s )!.Expanded );

        var color = At( 0, ColorRing );
        s.Move( color.X, color.Y );
        Assert.Null( Visual( s )!.Expanded );
    }

    /// <summary>The Shapes group's tools reach past its wedge; the way out to Rectangle crosses the Highlighter's.</summary>
    [Fact]
    public void CrossingANeighbourOnTheWayToAGroupsToolKeepsTheGroupOpen( )
    {
        var s = Open( );
        var shapes = At( 90, ToolRing );
        var across = At( 62, 95 );
        var rectangle = At( 54, ChildRing );

        s
            .Move( shapes.X, shapes.Y )
            .Move( across.X, across.Y );

        Assert.Equal( 2, Visual( s )!.Expanded );
        Assert.True( Visual( s )!.Tools[1].Hovered );
        s.Move( rectangle.X, rectangle.Y );
        Click( s, rectangle );
        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );

        var pen = At( 0, ToolRing );
        s = Open( )
            .Move( shapes.X, shapes.Y )
            .Move( pen.X, pen.Y );

        Assert.Null( Visual( s )!.Expanded );
    }

    [Fact]
    public void TheCurrentToolAndItsGroupAreMarked( )
    {
        Assert.True( Visual( Open( ) )!.Tools[0].Active );
        Assert.True( Visual( Open( "enter_ellipse_mode" ) )!.Tools[2].Active );
        Assert.True( Visual( Open( "enter_sticky_note_mode" ) )!.Tools[5].Active );
        Assert.False( Visual( Open( "enter_sticky_note_mode" ) )!.Tools[6].Active );
        Assert.Equal( "F", Visual( Open( ) )!.Tools[0].Key );
    }

    [Fact]
    public void AMiddlePressOpensItThereAndShowsItOnlyAfterAMoment( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Middle );

        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );
        Assert.Null( Visual( s ) );
        s.Advance( 230 );
        Assert.NotNull( Visual( s ) );
        s.Release( button: MouseButton.Middle );
        Assert.Equal( "radial-menu", s.Surfaces.Last( ) );
        Click( s, At( 45, ToolRing ) );
        Assert.Equal( Tool.Highlighter, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void AReleaseWithoutTravelShowsTheMenuAtOnce( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Middle )
            .Release( button: MouseButton.Middle );

        Assert.NotNull( Visual( s ) );
    }

    [Theory]
    [InlineData( 0, 0 )]
    [InlineData( 230, 230 )]
    public void AFlickPicksByDirectionAtAnyDistance( int before, int during )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Middle )
            .Advance( before );

        s
            .Move( 100, 300 )
            .Advance( during );

        s.Release( button: MouseButton.Middle );

        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void AQuickFlickNeverShowsTheMenu( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Middle )
            .Move( 400, 220 );

        Assert.Null( Visual( s ) );
        s.Release( button: MouseButton.Middle );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void AFlickBackToTheStartCancels( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Press( 400, 300, button: MouseButton.Middle )
            .Move( 470, 300 )
            .Move( 410, 305 )
            .Release( button: MouseButton.Middle );

        Assert.Equal( Tool.Arrow, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );

        // On an output too small for the whole menu, the unseen flick still cancels within the distance that armed it.
        var small = Scenario
            .Start( size: new( 300, 500 ) )
            .Command( CommandNames.EnterArrowMode )
            .Press( 150, 250, button: MouseButton.Middle )
            .Move( 150, 200 )
            .Move( 150, 225 )
            .Release( button: MouseButton.Middle );

        Assert.Equal( Tool.Arrow, small.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, small.Surfaces );
    }

    [Fact]
    public void AFlickIntoAGroupOpensItInsteadOfPickingBlind( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Middle )
            .Move( 520, 300 )
            .Release( button: MouseButton.Middle );

        Assert.Equal( 2, Visual( s )!.Expanded );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ASightedReleaseOnAGroupsToolPicksIt( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Middle )
            .Advance( 230 );

        var shapes = At( 90, ToolRing );
        var redaction = At( 150, ChildRing );

        s
            .Move( shapes.X, shapes.Y )
            .Move( redaction.X, redaction.Y )
            .Release( button: MouseButton.Middle );

        Assert.Equal( Tool.Redaction, s.Session.Tools.CurrentTool );
    }

    /// <summary>Near an edge the menu moves in; before it shows, a flick is still read from the press itself.</summary>
    [Fact]
    public void ABlindFlickNearAnEdgeIsReadFromThePress( )
    {
        var s = Scenario
            .Start( )
            .Press( 20, 300, button: MouseButton.Middle )
            .Move( 20, 240 )
            .Release( button: MouseButton.Middle );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Press( 20, 300, button: MouseButton.Middle )
            .Move( 20, 380 )
            .Release( button: MouseButton.Middle );

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void AColourAppliesToTheNextDrawingAndClosesTheMenu( )
    {
        var s = Open( );
        var color = Visual( s )!.Colors[2].Color;

        Click( s, At( 120, ColorRing ) );

        Assert.Equal( color, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void AColourUnderHighlightChangesThePenAndTheNextRingUsesIt( )
    {
        var config = new AppConfig { ClickHighlight = new( ) { UsePenColor = true } };
        var s = Scenario.StartCanvas( config ).Command( CommandNames.ToggleHighlightPointer );
        s.Move( Center.X, Center.Y ).Command( CommandNames.ToggleRadialMenu );
        var color = Visual( s )!.Colors[2].Color;

        Click( s, At( 120, ColorRing ) );
        Assert.Equal( color, s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        s.Press( Center.X, Center.Y ).Release( );

        var ring = Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<PresentationVisual>( ) );
        Assert.Equal( color with { A = 255 }, ring.ClickOutline );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( CommandNames.ToggleHighlightPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void AColourRecoloursTheSelectionAsOneStep( string? pointer )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 100, 100 )
            .Move( 200, 150 )
            .Release( )
            .Press( 150, 125, Modifiers.Alt )
            .Release( Modifiers.Alt );

        if ( pointer is not null )
        {
            s.Command( pointer );
        }

        s.Move( Center.X, Center.Y ).Command( CommandNames.ToggleRadialMenu );

        var color = Visual( s )!.Colors[3].Color;
        Assert.Single( s.App.State.Selection );
        var pen = s.Session.Tools.StyleFor( Tool.Pen ).Stroke;

        Click( s, At( 180, ColorRing ) );

        Assert.Equal( color, s.Scene.Shapes.Single( )
            .Style.Stroke );

        Assert.Equal( pen, s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( 2, s.UndoCount );
    }
}
