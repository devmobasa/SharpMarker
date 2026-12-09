using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FindTextTests
{
    [Fact]
    public void MatchesAllTextKindsInReadingOrderWithoutEditingTheDocument( )
    {
        var text = Text( "HELLO 12 中文测试", 400, 180 );
        // The note's padding aligns its top with the plain text, so left-to-right breaks the tie.
        var sticky = Text( "hello 12 中文便签", 100, 190 ) with { TextStyle = new( "Sans", 20, Background: new Rgba( 255, 220, 90 ) ) };
        var callout = new CalloutShape { Id = ShapeId.New( ), Placement = new( new( 200, 300 ), 0 ), Style = Style, Number = 12 };
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 400, 400 ), 0 ),
            Style = Style,
            Start = new( 0, 0 ),
            End = new( 100, 0 ),
            Label = 12
        };
        var s = Start( [arrow, text, callout, sticky] );
        var before = s.Session;
        s
            .Key( TestKeys.CtrlF )
            .Text( "12" );

        Assert.Equal( "1/4", Count( s ) );
        Assert.Equal( new[] { sticky.Id, text.Id, callout.Id, arrow.Id }, HighlightedShapes( s ) );
        Assert.Equal( sticky.Id, CurrentShape( s ) );
        s.Key( TestKeys.ShiftEnter );
        Assert.Equal( "4/4", Count( s ) );
        Assert.Equal( arrow.Id, CurrentShape( s ) );
        s.Key( TestKeys.Enter );
        Assert.Equal( "1/4", Count( s ) );
        s
            .Key( TestKeys.CtrlA )
            .Text( "hElLo" );

        Assert.Equal( "1/2", Count( s ) );
        s
            .Key( TestKeys.CtrlA )
            .Text( "文测" );

        Assert.Equal( "1/1", Count( s ) );
        Assert.Equal( text.Id, CurrentShape( s ) );
        Assert.Same( before, s.Session );
    }

    [Fact]
    public void ScopeAndNavigationFollowBoardAndPageOrderAndSurviveManualSwitches( )
    {
        var session = Session.Create( );
        var first = session.Document.Active;
        session = DocumentEdits.Create( session ).Value;
        var second = session.Document.Active;
        session = BoardEdits.Switch( session, BoardId.Whiteboard ).Value;
        var third = session.Document.Active;
        session = WithText( session, first.Id, Text( "needle first", 200, 200 ) );
        session = WithText( session, second.Id, Text( "needle second", 200, 200 ) );
        session = WithText( session, third.Id, Text( "needle third", 200, 200 ) );
        session = session with { Document = session.Document.Activate( first.Id ) };
        var histories = session.Histories;
        var s = Scenario
            .Start( session: session )
            .Key( TestKeys.CtrlF )
            .Text( "needle" );

        Assert.Equal( "1/1", Count( s ) );
        Click( s, "find-text:scope" );
        Assert.Equal( "1/3", Count( s ) );
        s.Key( TestKeys.Enter );
        Assert.Equal( second.Id, s.Scene.Id );
        Assert.Equal( "2/3", Count( s ) );
        s.Key( TestKeys.Enter );
        Assert.Equal( third.Id, s.Scene.Id );
        Assert.Equal( BoardId.Whiteboard, s.Session.Document.ActiveBoard.Id );
        Assert.Equal( "3/3", Count( s ) );
        s.Key( TestKeys.Enter );
        Assert.Equal( first.Id, s.Scene.Id );
        s.Command( "next_scene" );
        Assert.Equal( second.Id, s.Scene.Id );
        Assert.Equal( "needle", Field( s ).Text );
        Assert.Equal( "2/3", Count( s ) );
        Click( s, "find-text:scope" );
        Assert.Equal( "1/1", Count( s ) );
        Assert.Same( histories, s.Session.Histories );
        Assert.Equal( session.PageOffsets, s.Session.PageOffsets );
        Assert.Equal( session.Document.Scenes, s.Session.Document.Scenes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RevealMovesOnlyMovableBoardsAndKeepsZoomAndPanValid( bool board )
    {
        var shapes = ImmutableArray.Create<Shape>( Text( "visible", 200, 200 ), Text( "outside", 1800, 1400 ),
            Text( "oversized " + new string( 'x', 150 ), 1800, 1400 ) );
        var session = Session.Create( start: board ? BoardId.Whiteboard : BoardId.Overlay );
        var scene = session.Document.Active with { Shapes = shapes };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        var s = Scenario.Start( session: session )
            .Key( TestKeys.CtrlF )
            .Text( "visible" );

        var view = s.App.State.Viewport;
        Assert.Equal( new Viewport( new( 800, 600 ) ), view );
        s
            .Key( TestKeys.CtrlA )
            .Text( "outside" )
            .Advance( 400 );

        Assert.Equal( default, s.App.State.Viewport.Pan );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( board, s.App.Availability( "reset_canvas_position" ).Available );
        if ( board )
        {
            Assert.NotEqual( default, s.App.State.Viewport.Offset );
            var shown = s.App
                .Build( )
                .Single( node => node.Payload is FindHighlightVisual ).Bounds;
            Assert.InRange( shown.Center.X, 0, 800 );
            Assert.InRange( shown.Center.Y, 60, 600 );
        }
        else
        {
            Assert.Equal( view, s.App.State.Viewport );
        }

        s
            .Key( TestKeys.CtrlA )
            .Text( "oversized" )
            .Advance( 400 );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( default, s.App.State.Viewport.Pan );
        Assert.False( s.App.Availability( "reset_zoom" ).Available );
        if ( board )
        {
            var shown = s.App
                .Build( )
                .Single( node => node.Payload is FindHighlightVisual ).Bounds;
            Assert.InRange( shown.Left, -4, 20 );
            s.Command( "reset_canvas_position" );
            Assert.Equal( default, s.App.State.Viewport.Offset );
        }

        s.Command( "new_scene" );
        Assert.Equal( default, s.App.State.Viewport.Pan );
        Assert.Equal( default, s.App.State.Viewport.Offset );
    }

    [Fact]
    public void RevealOnAZoomedLivePageUsesClampedPanAndHonoursTheLock( )
    {
        var s = Start( [Text( "outside", 1800, 1400 )] );
        s
            .Move( 400, 300 )
            .Command( "zoom_in" );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'a', 64 ) ), true ), new byte[] { 1 } ) );
        s.Command( "toggle_zoom_lock" );
        var locked = s.App.State.Viewport;
        s
            .Key( TestKeys.CtrlF )
            .Text( "outside" );

        Assert.Equal( locked, s.App.State.Viewport );
        s
            .Command( "toggle_zoom_lock" )
            .Key( TestKeys.Enter );

        var view = s.App.State.Viewport;
        Assert.Equal( new Vector2( -(view.Zoom - 1) * 800, -(view.Zoom - 1) * 600 ), view.Pan );
        Assert.Equal( default, view.Offset );
        Assert.Equal( locked.Zoom, view.Zoom );
    }

    [Fact]
    public void EditsUndoAndDeletedPagesRefreshResultsWhileAQueryStaysOpen( )
    {
        var shape = Text( "hello", 200, 200 );
        var s = Start( [shape] )
            .Key( TestKeys.CtrlF )
            .Text( "hello" );

        Assert.Equal( "1/1", Count( s ) );
        s.Command( "clear_canvas" );
        Assert.Equal( "No matches", Count( s ) );
        Assert.True( Field( s ).Error );
        s.Command( "undo" );
        Assert.Equal( "1/1", Count( s ) );
        Assert.False( Field( s ).Error );
        s.Command( "new_scene" );
        Assert.Equal( "No matches", Count( s ) );
        s.Command( "delete_scene" );
        Assert.Equal( "1/1", Count( s ) );
    }

    private static readonly Style Style = new( new( 30, 30, 30 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private static TextShape Text( string text, float x, float y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = Style,
        Text = text,
        TextStyle = new( "Sans", 20 )
    };

    private static Scenario Start( ImmutableArray<Shape> shapes )
    {
        var session = Session.Create( );
        var scene = session.Document.Active with { Shapes = shapes, NextCallout = 13, NextArrowLabel = 13 };
        session = session with { Document = session.Document with { Scenes = [scene] } };

        return Scenario.Start( session: session );
    }

    private static Session WithText( Session session, SceneId page, TextShape text ) => session with
    {
        Document = session.Document with { Scenes = [.. session.Document.Scenes.Select( scene => scene.Id == page ? scene with { Shapes = [text] } : scene )] }
    };

    private static DisplayNode Node( Scenario s, string name ) => s.App
        .Build( )
        .Single( node => node.Key.Owner == name );

    private static string Count( Scenario s ) => Assert.IsType<WidgetVisual>( Node( s, "find-text:count" ).Payload ).Label;

    private static InlineTextFieldVisual Field( Scenario s ) => Assert.IsType<InlineTextFieldVisual>( Node( s, "find-text:field" ).Payload );

    private static void Click( Scenario s, string name )
    {
        var node = Node( s, name );
        var point = node.Bounds.Center + node.Offset;
        s
            .Press( point.X, point.Y )
            .Release( );
    }

    private static ShapeId[] HighlightedShapes( Scenario s ) => [.. s.App
        .Build( )
        .Where( node => node.Payload is FindHighlightVisual )
        .Select( node => node.Key.Shape!.Value )];

    private static ShapeId CurrentShape( Scenario s ) => s.App
        .Build( )
        .Single( node => node.Payload is FindHighlightVisual { Current: true } ).Key.Shape!.Value;
}
