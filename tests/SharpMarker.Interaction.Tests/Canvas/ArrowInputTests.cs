using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ArrowInputTests
{
    [Fact]
    public void BendPropertyWheelUsesTenthsInsteadOfJumpingToTheLimit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ArrowStyleCurved )
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:bend" ).Bounds.Center;

        s
            .Move( row.X, row.Y )
            .Scroll( 1 );

        Assert.InRange( Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Bend, 0.34999f, 0.35001f );

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.Undo );

        Assert.Equal( 0.25f, Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Bend );
    }

    [Fact]
    public void ClearingAnArrowLabelKeepsItsNumberingDefaultAndIsUndoable( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ToggleNumberedArrows )
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var clear = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:clear-arrow-label" ).Bounds.Center;

        s
            .Press( clear.X, clear.Y )
            .Release( )
            .Key( TestKeys.Escape );

        Assert.Null( Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Label );

        Assert.True( s.Session.Tools.Arrow.Numbered );
        Assert.Equal( 2, s.Scene.NextArrowLabel );
        s.Command( CommandNames.Undo );
        Assert.Equal( 1, Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Label );
    }

    [Fact]
    public void ArrowToolbarChoosesTheStyleHeadsAndNumberingForTheNextDrawing( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode );

        foreach ( var owner in new[] { "toolbar:arrow-style-pointy", "toolbar:arrow-heads-start", "toolbar:arrow-numbered" } )
        {
            var button = s
                .App.Build( )
                .Single( node => node.Key.Owner == owner ).Bounds.Center;

            s
                .Press( button.X, button.Y )
                .Release( );
        }

        s
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( );

        var arrow = Assert.IsType<ArrowShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( ArrowStyle.Pointy, arrow.ArrowStyle );
        Assert.Equal( ArrowHeads.Start, arrow.Heads );
        Assert.Equal( 1, arrow.Label );
        Assert.Equal( 12, arrow.LabelSize );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void TheToolbarAndToolMenuRestartArrowNumbersAtOne( )
    {
        // Wide enough that the arrow controls stay on the strip; a narrower output moves them into the toolbar's style overflow.
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterArrowMode );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:arrow-restart-labels" );
        s.Command( CommandNames.ToggleNumberedArrows );
        Assert.False( Assert.IsType<WidgetVisual>( Restart( s )
                .Payload )
            .Enabled );

        s
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( )
            .Press( 300, 350 )
            .Move( 500, 350 )
            .Release( );

        Assert.Equal( 3, s.Scene.NextArrowLabel );

        var button = Restart( s );
        Assert.True( Assert.IsType<WidgetVisual>( button.Payload )
            .Enabled );

        s
            .Press( button.Bounds.Center.X, button.Bounds.Center.Y )
            .Release( );

        Assert.Equal( 1, s.Scene.NextArrowLabel );
        s
            .Press( 300, 450 )
            .Move( 500, 450 )
            .Release( );

        Assert.Equal( [1, 2, 1], s.Scene.Shapes.Select( shape => Assert.IsType<ArrowShape>( shape )
            .Label ) );

        s
            .Command( CommandNames.Undo )
            .Command( CommandNames.Undo );

        Assert.Equal( 3, s.Scene.NextArrowLabel );

        s.Command( CommandNames.OpenSelectionProperties );
        var submenu = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true } visual and { Label: "Tool" } );

        s
            .Press( submenu.Bounds.Center.X, submenu.Bounds.Center.Y )
            .Release( );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Restart arrow labels" } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Equal( 1, s.Scene.NextArrowLabel );

        static DisplayNode Restart( Scenario s ) => s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:arrow-restart-labels" );
    }

    [Fact]
    public void AStyleCommandFinishesTheBendBeforeChangingItsColor( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ArrowStyleCurved )
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:bend" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X, handle.Y + 25 )
            .Command( CommandNames.SetSelectionStrokeColor, new Rgba( 20, 80, 200 ) )
            .Release( );

        var arrow = Assert.IsType<ArrowShape>( s.Scene.Shapes[0] );
        Assert.InRange( arrow.Bend, 0.49999f, 0.50001f );
        Assert.Equal( new Rgba( 20, 80, 200 ), arrow.Style.Stroke );
        Assert.Equal( 3, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.InRange( Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Bend, 0.49999f, 0.50001f );

        s.Command( CommandNames.Undo );
        Assert.Equal( 0.25f, Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Bend );
    }

    [Fact]
    public void ArrowPropertiesCycleChoicesAndRepeatTheLastEdit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:arrowStyle:Pointy" ).Bounds.Center;

        s
            .Press( row.X, row.Y )
            .Release( );

        Assert.Equal( ArrowStyle.Pointy, Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .ArrowStyle );

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.Undo )
            .Command( CommandNames.RepeatLastObjectAction );

        Assert.Equal( ArrowStyle.Pointy, Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .ArrowStyle );
    }

    [Fact]
    public void NumberedArrowDefaultsApplyToNewShapesAndTheirCounterIsUndoable( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ArrowStyleCurved )
            .Command( CommandNames.ArrowHeadsBoth )
            .Command( CommandNames.ToggleNumberedArrows );

        s
            .Press( 300, 250 )
            .Move( 500, 250 )
            .Release( );

        var first = Assert.IsType<ArrowShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( ArrowStyle.Curved, first.ArrowStyle );
        Assert.Equal( ArrowHeads.Both, first.Heads );
        Assert.Equal( 0.25f, first.Bend );
        Assert.Equal( 1, first.Label );
        Assert.Equal( 2, s.Scene.NextArrowLabel );
        s.Command( CommandNames.Undo );
        Assert.Equal( 1, s.Scene.NextArrowLabel );
        Assert.Empty( s.Scene.Shapes );
        s
            .Command( CommandNames.Redo )
            .Command( CommandNames.RestartArrowLabels );

        Assert.Equal( 1, s.Scene.NextArrowLabel );
        s
            .Press( 300, 400 )
            .Move( 500, 400 )
            .Release( );

        Assert.Equal( 1, Assert.IsType<ArrowShape>( s.Scene.Shapes[1] )
            .Label );

        Assert.Equal( 2, s.Scene.NextArrowLabel );
    }

    [Fact]
    public void BendPressJumpsPreviewAndReleaseCommitsOneStepWhileEscapeRestores( )
    {
        var session = Session.Create( );
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 250 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Arrow ),
            End = new( 200, 0 ),
            ArrowStyle = ArrowStyle.Curved,
            Bend = 0.5f
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [arrow] }] } };
        var s = Scenario
            .Start( session: session )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:bend" ).Bounds.Center;

        s.Press( handle.X, handle.Y + 3 );
        var document = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        var visual = Assert.IsType<ResizeVisual>( document.Preview );
        var preview = Assert.IsType<ArrowShape>( visual.Resolve( arrow, s.App.State.Kinds, s.App.State.ShapeContext ) );
        Assert.InRange( preview.Bend, 0.52999f, 0.53001f );
        s.Release( );
        Assert.Equal( preview, s.Scene.Shapes[0] );
        Assert.Equal( 1, s.UndoCount );
        handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:bend" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X, handle.Y + 35, Modifiers.Shift )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Equal( preview, s.Scene.Shapes[0] );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( arrow, s.Scene.Shapes[0] );
    }
}
