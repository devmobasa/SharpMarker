using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ConnectorMarginTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReleasingAnAttachedEndInItsWideCalloutsMarginKeepsTheOutlinedAttachment( bool startEnd )
    {
        var s = Start( calloutWidth: 21 );
        Draw( s, startX: startEnd ? 100 : 510, endX: startEnd ? 510 : 100 );
        var before = Arrow( s );
        Assert.Equal( s.Scene.Shapes[0].Id, startEnd ? before.StartAttachment : before.EndAttachment );

        BeginEndDrag( s, startEnd );
        s.Move( 134, 200 );
        Assert.Contains( Outlines( s ), node => node.Bounds == Bounds( s, s.Scene.Shapes[0] ) );
        s.Release( );

        var after = Arrow( s );
        Assert.Equal( s.Scene.Shapes[0].Id, startEnd ? after.StartAttachment : after.EndAttachment );
        Assert.Equal( s.Scene.Shapes[1].Id, startEnd ? after.EndAttachment : after.StartAttachment );
        Assert.Empty( Outlines( s ) );
    }

    [Fact]
    public void MarginAttachmentsNumberTheTextInCopyAsMarkdownAndAltOrDisabledAttachmentsLeaveItPlain( )
    {
        var s = Start( );
        Draw( s );
        var arrow = Arrow( s );
        Assert.Equal( s.Scene.Shapes[0].Id, arrow.StartAttachment );
        Assert.Equal( s.Scene.Shapes[1].Id, arrow.EndAttachment );

        s.App.State.Selection = [s.Scene.Shapes[1].Id];
        s.Command( CommandNames.CopyAsMarkdown );
        Assert.Equal( "7. Linked text\n", Assert.Single( s.Effects.OfType<CopyMarkdown>( ) ).Text );

        var alt = Start( );
        alt
            .Press( 122, 200 )
            .Move( 496, 200, Modifiers.Alt );

        Assert.Empty( Outlines( alt ) );
        alt.Release( Modifiers.Alt );
        Assert.False( Connectors.HasAttachment( Arrow( alt ) ) );
        Assert.Empty( Outlines( alt ) );

        var disabled = Start( new( ) { Drawing = new( ) { ArrowsAttach = false } } );
        Draw( disabled );
        Assert.False( Connectors.HasAttachment( Arrow( disabled ) ) );
    }

    [Fact]
    public void ZoomHalvesTheConfiguredScreenMarginInSceneUnits( )
    {
        var normal = Start( );
        Draw( normal, startX: 125 );
        Assert.NotNull( Arrow( normal ).StartAttachment );

        var zoomed = Start( );
        zoomed.App.State.Viewport = zoomed.App.State.Viewport with { Zoom = 2 };
        Draw( zoomed, startX: 125, endX: 498 );
        Assert.Null( Arrow( zoomed ).StartAttachment );
        Assert.NotNull( Arrow( zoomed ).EndAttachment );

        var nearer = Start( );
        nearer.App.State.Viewport = nearer.App.State.Viewport with { Zoom = 2 };
        Draw( nearer, startX: 123 );
        Assert.NotNull( Arrow( nearer ).StartAttachment );

        var smaller = Start( new( ) { Drawing = new( ) { HitTolerance = 2 } } );
        Draw( smaller, startX: 125 );
        Assert.Null( Arrow( smaller ).StartAttachment );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TailOutlineStaysVisibleAlongsideTheHoveredTargetUntilReleaseOrCancel( bool cancel )
    {
        var s = Start( );
        s
            .Press( 100, 200 )
            .Move( 300, 200 );

        var tail = Assert.Single( Outlines( s ) );
        Assert.Equal( Bounds( s, s.Scene.Shapes[0] ), tail.Bounds );

        s.Move( 510, 200 );
        var both = Outlines( s );
        Assert.Equal( 2, both.Length );
        var keys = both
            .Select( node => node.Key )
            .Distinct( );

        Assert.Equal( 2, keys.Count( ) );
        Assert.Contains( both, node => node.Key == tail.Key && node.Bounds == tail.Bounds );
        Assert.Contains( both, node => node.Bounds == Bounds( s, s.Scene.Shapes[1] ) );
        Assert.Equal( both, Outlines( s ) );

        s.Move( 105, 200 );
        Assert.Equal( tail, Assert.Single( Outlines( s ) ) );
        s.Move( 510, 200 );
        if ( cancel )
        {
            s.Key( "Escape" );
            Assert.Empty( s.Scene.Shapes.OfType<ArrowShape>( ) );
        }
        else
        {
            s.Release( );
            Assert.NotNull( Arrow( s ).StartAttachment );
        }

        Assert.Empty( Outlines( s ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DraggingEitherEndAttachesWithinTheMarginAndOutlinesTheOtherAttachment( bool startEnd )
    {
        var s = Start( );
        Draw( s, startX: 100, endX: 510 );
        BeginEndDrag( s, startEnd );
        var other = s.Scene.Shapes[startEnd ? 1 : 0];
        Assert.Equal( Bounds( s, other ), Assert.Single( Outlines( s ) ).Bounds );

        s.Move( startEnd ? 122 : 496, 200 );
        Assert.Equal( 2, Outlines( s ).Length );
        s.Release( );
        Assert.Equal( s.Scene.Shapes[0].Id, Arrow( s ).StartAttachment );
        Assert.Equal( s.Scene.Shapes[1].Id, Arrow( s ).EndAttachment );
        Assert.Empty( Outlines( s ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DraggingAnEndOntoTheOtherEndsTargetKeepsOnlyTheOtherAttachment( bool startEnd )
    {
        var s = Start( );
        Draw( s, startX: 100, endX: 510 );
        BeginEndDrag( s, startEnd );
        s.Move( startEnd ? 510 : 100, 200 );
        Assert.Single( Outlines( s ) );
        s.Release( );

        var arrow = Arrow( s );
        Assert.Null( startEnd ? arrow.StartAttachment : arrow.EndAttachment );
        Assert.Equal( s.Scene.Shapes[startEnd ? 1 : 0].Id, startEnd ? arrow.EndAttachment : arrow.StartAttachment );
    }

    private static void BeginEndDrag( Scenario s, bool startEnd )
    {
        s.Command( CommandNames.EnterSelectMode );
        var arrow = Arrow( s );
        s.App.State.Selection = [arrow.Id];

        var dragged = startEnd ? arrow.Start : arrow.End;
        var press = s.App.State.Viewport.ToScreen( arrow.Placement.Origin + new Vector2( dragged.X, dragged.Y ) );

        s
            .Press( press.X, press.Y )
            .Move( 300, 300 );
    }

    private static Scenario Start( AppConfig? config = null, float calloutWidth = 6 )
    {
        var session = Session.Create( );
        var ink = session.Tools.StyleFor( Tool.Callout ) with { Width = calloutWidth };

        // callout
        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 200 ), 0 ),
            Style = ink,
            Radius = 18,
            Number = 7
        };

        // text
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 500, 190 ), 0 ),
            Style = ink,
            Text = "Linked text",
            TextStyle = new( "Sans", 20 )
        };

        // page
        var page = session.Document.Active with { Shapes = [callout, text], NextCallout = 8 };
        session = session with { Document = session.Document with { Scenes = [page] } };

        return Scenario
            .StartCanvas( config, session, new( 1400, 800 ) )
            .Command( CommandNames.EnterArrowMode );
    }

    private static void Draw( Scenario s, Modifiers mods = Modifiers.None, float startX = 122, float endX = 496 )
    {
        var view = s.App.State.Viewport;
        var start = view.ToScreen( new Point2( startX, 200 ) );
        var end = view.ToScreen( new Point2( endX, 200 ) );

        s
            .Press( start.X, start.Y )
            .Move( end.X, end.Y, mods )
            .Release( mods );
    }

    private static ArrowShape Arrow( Scenario s ) => s
        .Scene.Shapes.OfType<ArrowShape>( )
        .Single( );

    private static DisplayNode[] Outlines( Scenario s ) => s.App
        .Build( )
        .Where( node => node.Payload is GuideVisual { Outline: true } )
        .ToArray( );

    private static Rect2 Bounds( Scenario s, Shape shape ) => s.App.State.Viewport.ToScreen( s.App.State.Kinds.WorldBounds( shape, s.App.State.ShapeContext ) );
}
