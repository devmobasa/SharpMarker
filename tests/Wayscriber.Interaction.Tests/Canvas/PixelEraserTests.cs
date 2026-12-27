using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

public sealed class PixelEraserTests
{
    private static Session Mixed( out ImmutableArray<Shape> shapes )
    {
        var session = Session.Create( );
        var pen = session.Tools.StyleFor( Tool.Pen );
        var group = GroupId.New( );

        StrokeShape Ink( float y, Style style, StrokeKind kind = StrokeKind.Pen ) => new( )
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, y ), 0 ),
            Style = style,
            Points = [new( 0, 0 ), new( 200, 0 ), new( 400, 0 )],
            Kind = kind
        };

        shapes =
        [
            Ink( 300, pen ),
            Ink( 320, session.Tools.StyleFor( Tool.Highlighter ), StrokeKind.Highlighter ),
            new LineShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100, 340 ), 0 ),
                Style = pen,
                End = new( 400, 0 )
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100, 350 ), 0 ),
                Style = pen,
                End = new( 400, 0 )
            },
            new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 250, 360 ), 0 ),
                Style = pen,
                Size = new( 100, 20 )
            },
            new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 280, 230 ), 0 ),
                Style = pen,
                Text = "ink",
                TextStyle = new( "Sans", 20 )
            },
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 280, 255 ), 0 ),
                Style = pen,
                Area = new( RedactionAreaKind.Rectangle, new( 40, 20 ) ),
                Mode = RedactionMode.Secure,
                Strength = 12
            },
            Ink( 390, pen ) with { Locked = true },
            Ink( 410, pen ) with { Group = group },
            new LineShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 600, 410 ), 0 ),
                Style = pen,
                End = new( 50, 0 ),
                Group = group,
                Locked = true
            }
        ];

        return session.WithPageOnSolidBoard( session.Document.Scenes[0] with { Shapes = shapes }, new( 248, 249, 252 ) );
    }

    private static Scenario PixelEraser( Session session, float width = 20 ) =>
        Scenario
            .Start( session: session )
            .Command( CommandNames.EraserModePixel )
            .Command( CommandNames.SetDrawingThickness, width );

    private static StrokeEraseVisual Instruction( Scenario s ) =>
        Assert.IsType<StrokeEraseVisual>( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( )
            .Preview );

    [Fact]
    public void ADragCutsOnlyInkLiveAndCommitsThePreviewedPiecesAsOneUndoStep( )
    {
        var s = PixelEraser( Mixed( out var shapes ) );
        var scene = s.Scene;
        var undo = s.UndoCount;

        s
            .Press( 300, 200 )
            .Move( 300, 280 )
            .Move( 300, 470 );

        var instruction = Instruction( s );
        Assert.Same( scene, s.Scene );
        Assert.True( instruction
            .Pieces.Keys.ToHashSet( )
            .SetEquals( [shapes[0].Id, shapes[1].Id] ) );

        Assert.Equal( 2, instruction.Pieces[shapes[0].Id].Length );
        Assert.Equal( 2, instruction.Pieces[shapes[1].Id].Length );
        Assert.Equal( 12, s.App.State.Preview!.Shapes.Length );

        s.Release( );

        Assert.Equal( undo + 1, s.UndoCount );
        Shape[] expected = [.. instruction.Pieces[shapes[0].Id], .. instruction.Pieces[shapes[1].Id], .. shapes[2..]];
        Assert.Equal( expected.Length, s.Scene.Shapes.Length );
        for ( var index = 0; index < expected.Length; index++ )
        {
            Assert.Same( expected[index], s.Scene.Shapes[index] );
        }

        var pen = Assert.IsType<StrokeShape>( s.Scene.Shapes[0] );
        Assert.Equal( shapes[0].Id, pen.Id );
        Assert.Equal( 300 - 13 - 100, pen.Points[^1].X, 3 );
        Assert.Equal( 300 + 13 - 100, (( StrokeShape ) s.Scene.Shapes[1]).Points[0].X, 3 );
        Assert.Null( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( )
            .Preview );

        s.Command( CommandNames.Undo );
        Assert.Equal( shapes, s.Scene.Shapes );
        s.Command( CommandNames.Redo );
        Assert.Equal( expected, s.Scene.Shapes );
    }

    [Fact]
    public void EscapeCancelsTheGestureAndRestoresTheDrawingWithoutHistory( )
    {
        var s = PixelEraser( Mixed( out var shapes ) );
        var scene = s.Scene;
        var undo = s.UndoCount;

        s
            .Press( 300, 200 )
            .Move( 300, 470 );

        Assert.NotEmpty( Instruction( s )
            .Pieces );

        s.Key( TestKeys.Escape );

        Assert.Same( scene, s.Scene );
        Assert.Null( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( )
            .Preview );

        s
            .Move( 320, 200 )
            .Release( );

        Assert.Same( scene, s.Scene );
        Assert.Equal( undo, s.UndoCount );
        Assert.Equal( shapes, s.Scene.Shapes );
    }

    [Fact]
    public void AZoomedViewErasesTheSceneAreaUnderTheBrushAndDrawsTheBrushAtScreenSize( )
    {
        var s = PixelEraser( Mixed( out var shapes ) )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ZoomIn );

        var view = s.App.State.Viewport;
        Assert.True( view.Zoom > 1.4f );
        var top = view.ToScreen( new Point2( 260, 288 ) );
        var bottom = view.ToScreen( new Point2( 260, 301 ) );

        s.Move( top.X, top.Y );
        var brush = Assert.IsType<EraserBrushVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "eraser-brush" )
            .Payload );

        Assert.Equal( top, brush.Center );
        Assert.Equal( 10 * view.Zoom, brush.Radius, 3 );
        s
            .Press( top.X, top.Y )
            .Move( bottom.X, bottom.Y )
            .Release( );

        var pieces = s
            .Scene.Shapes.Where( shape => shape is StrokeShape { Placement.Origin.Y: 300 } )
            .Cast<StrokeShape>( )
            .ToArray( );

        Assert.Equal( 2, pieces.Length );
        Assert.Equal( 260 - 13 - 100, pieces[0]
            .Points[^1].X, 2 );

        Assert.Equal( 260 + 13 - 100, pieces[1]
            .Points[0].X, 2 );

        Assert.Contains( shapes[1], s.Scene.Shapes );
    }

    [Fact]
    public void TheBrushOutlineFollowsTheCanvasPointerOnlyInPixelMode( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterObjectEraserMode )
            .Move( 200, 400 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );

        s
            .Command( CommandNames.EraserModePixel )
            .Move( 210, 400 );

        var node = s
            .App.Build( )
            .Single( item => item.Key.Owner == "eraser-brush" );

        var brush = Assert.IsType<EraserBrushVisual>( node.Payload );
        Assert.Equal( new Point2( 210, 400 ), brush.Center );
        Assert.Equal( s.Session.Tools.StyleFor( Tool.Eraser )
                          .Width /
                      2, brush.Radius );

        Assert.True( node.Bounds.Width > brush.Radius * 2 );

        var pixel = s
            .App.Build( )
            .Single( item => item.Key.Owner == "toolbar:eraser-pixel" ).Bounds.Center;

        s.Move( pixel.X, pixel.Y );
        Assert.DoesNotContain( s.App.Build( ), item => item.Key.Owner == "eraser-brush" );
        s
            .Move( 210, 400 )
            .Command( CommandNames.OpenCommandPalette );

        Assert.DoesNotContain( s.App.Build( ), item => item.Key.Owner == "eraser-brush" );
    }

    [Fact]
    public void ModeCommandsSelectTheEraserWhileTheModeStaysOutOfTheSavedSession( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EraserModePixel );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
        Assert.Contains( "● Pixel eraser · 24 px", Status( s ) );

        var session = s.Session;
        s
            .Command( CommandNames.EraserModePixel )
            .Command( CommandNames.EraserModeObject );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( EraserMode.Object, s.App.State.EraserMode );
        Assert.Same( session, s.Session );
        Assert.Contains( "● Object eraser", Status( s ) );
        Assert.DoesNotContain( " px", Status( s ) );

        s.Command( CommandNames.ToggleEraserMode );
        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
        s
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.ToggleEraserMode );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( EraserMode.Object, s.App.State.EraserMode );
        Assert.Equal( EraserMode.Object, Scenario.Start( session: s.Session )
            .App.State.EraserMode );
    }

    [Fact]
    public void ModeChangesWaitForTheCurrentPointerGestureWithAVisibleReason( )
    {
        var s = PixelEraser( Mixed( out _ ) )
            .Press( 300, 200 )
            .Move( 300, 260 );

        var availability = s.App.Availability( CommandNames.EraserModeObject );
        Assert.Equal( RefusalReason.Busy, availability.Reason );
        Assert.Equal( "Finish the pointer interaction before changing the eraser", availability.Text );
        s.Command( CommandNames.ToggleEraserMode );
        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
        Assert.Equal( availability.Text, s.App.State.Notices.Text );
        Assert.False( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:eraser-object" )
            .Payload is WidgetVisual { Enabled: true } );

        s.Release( );
        Assert.True( s.App.Availability( CommandNames.ToggleEraserMode )
            .Available );

        s
            .Command( CommandNames.EnterTextMode )
            .Press( 500, 500 )
            .Release( )
            .Text( "draft" );

        Assert.Equal( "Finish typing first", s.App.Availability( CommandNames.EraserModePixel )
            .Text );
    }

    [Fact]
    public void TheToolbarPropertiesPopupAndPaletteAllChooseTheMode( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterObjectEraserMode );

        var nodes = s.App.Build( );
        Assert.True( Checked( nodes, "toolbar:eraser-object" ) );
        Assert.False( Checked( nodes, "toolbar:eraser-pixel" ) );
        Assert.DoesNotContain( nodes, node => node.Key.Owner == "toolbar:width" );

        var pixel = nodes.Single( node => node.Key.Owner == "toolbar:eraser-pixel" ).Bounds.Center;

        s
            .Press( pixel.X, pixel.Y )
            .Release( );

        nodes = s.App.Build( );
        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
        Assert.True( Checked( nodes, "toolbar:eraser-pixel" ) );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar:width" );

        s.App.OpenToolbarMenu( "style", new( 10, 10, 20, 20 ) );
        var objectRow = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:eraser-object" ).Bounds.Center;

        s
            .Press( objectRow.X, objectRow.Y )
            .Release( );

        Assert.Equal( EraserMode.Object, s.App.State.EraserMode );

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "pixel eraser" )
            .Key( TestKeys.Enter );

        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ThePropertiesPanelShowsTheEraserModeAndWidthWhenNothingIsSelected( )
    {
        var s = Scenario
            .Start( session: Mixed( out var shapes ) )
            .Command( CommandNames.EnterSelectMode );

        var target = s.App.State.Viewport.ToScreen( new Point2( 300, 370 ) );
        s
            .Press( target.X, target.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );

        s.Command( CommandNames.EraserModePixel );
        Assert.Empty( s.App.State.Selection );
        var nodes = s.App.Build( );
        Assert.True( Checked( nodes, "properties:eraser_mode_pixel" ) );
        Assert.False( Checked( nodes, "properties:eraser_mode_object" ) );
        Assert.Contains( nodes, node => node.Key.Owner == "properties:width" );
        Assert.Equal( shapes, s.Scene.Shapes );
    }

    [Fact]
    public void TheEraserKeepsItsOwnWidthSeparateFromTheDrawingTools( )
    {
        var s = Scenario.Start( );
        var pen = s.Session.Tools.StyleFor( Tool.Pen ).Width;

        Assert.Equal( 24, s.Session.Tools.StyleFor( Tool.Eraser )
            .Width );

        s
            .Command( CommandNames.EraserModePixel )
            .Move( 400, 400 )
            .Scroll( 2 );

        Assert.Equal( 26, s.Session.Tools.StyleFor( Tool.Eraser )
            .Width );

        Assert.Equal( pen, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.IncreaseThickness );

        Assert.True( s.Session.Tools.StyleFor( Tool.Pen )
                         .Width >
                     pen );

        Assert.Equal( 26, s.Session.Tools.StyleFor( Tool.Eraser )
            .Width );
    }

    [Fact]
    public void LockedInkAndInkInLockedGroupsIsNeverCut( )
    {
        var s = PixelEraser( Mixed( out var shapes ) );

        s
            .Press( 450, 380 )
            .Move( 450, 420 )
            .Release( );

        Assert.Equal( shapes, s.Scene.Shapes );
    }

    [Fact]
    public void TheBrushOutlineHidesDuringMiddleDragPan( )
    {
        var s = PixelEraser( Mixed( out _ ) )
            .Command( CommandNames.ZoomIn )
            .Move( 300, 300 );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );

        s
            .Press( 300, 300, button: MouseButton.Middle )
            .Move( 340, 320 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );

        s.Release( button: MouseButton.Middle );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );
    }

    [Fact]
    public void TheBrushOutlineHidesDuringSpaceBoardMove( )
    {
        var s = PixelEraser( Mixed( out _ ) )
            .Move( 300, 300 );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );

        s
            .Key( TestKeys.Space )
            .Press( 300, 300 )
            .Move( 340, 320 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );

        s
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );
    }

    private static string Status( Scenario s ) => (( StatusVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.Status )
        .Payload).Text;

    private static bool Checked( ImmutableArray<DisplayNode> nodes, string owner ) =>
        nodes.Single( node => node.Key.Owner == owner )
            .Payload is WidgetVisual { Checked: true };
}
