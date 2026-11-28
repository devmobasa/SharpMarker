using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MotionAllocationTests( ITestOutputHelper output )
{
    // L117 and architecture §9: scene-sized materialization belongs to commit, never pointer motion.
    [Theory]
    [InlineData( "freeform-polygon" )]
    [InlineData( "regular-polygon" )]
    [InlineData( "rotate" )]
    [InlineData( "rotate-all" )]
    [InlineData( "rotation-property-all" )]
    [InlineData( "move" )]
    [InlineData( "resize" )]
    [InlineData( "erase" )]
    [InlineData( "marquee" )]
    [InlineData( "slider" )]
    [InlineData( "grip" )]
    [InlineData( "typed-slider" )]
    [InlineData( "slider-all" )]
    [InlineData( "erase-new-targets" )]
    public void OneHundredMotionsHaveSmallSceneIndependentAllocation( string gesture )
    {
        var small = Measure( gesture, 10 );
        var large = Measure( gesture, 10_000 );
        output.WriteLine( $"{gesture}: {small} bytes at 10 shapes; {large} bytes at 10,000; 100 motions" );
        Assert.True( large < 131_072, $"{gesture}: {large} bytes for 100 motions" );
        Assert.True( large <= small + 32_768, $"{gesture}: {small} bytes at 10 shapes, {large} at 10,000" );
    }

    [Theory]
    [InlineData( "freeform-polygon" )]
    [InlineData( "regular-polygon" )]
    [InlineData( "rotate" )]
    [InlineData( "rotate-all" )]
    [InlineData( "rotation-property-all" )]
    [InlineData( "move-all" )]
    [InlineData( "resize" )]
    [InlineData( "marquee" )]
    [InlineData( "slider-all" )]
    [InlineData( "erase" )]
    [InlineData( "grip" )]
    [InlineData( "properties" )]
    [InlineData( "boards" )]
    [InlineData( "help" )]
    [InlineData( "sessions" )]
    [InlineData( "move" )]
    [InlineData( "move" + AttachedArrow )]
    [InlineData( "resize" + AttachedArrow )]
    [InlineData( "rotate" + AttachedArrow )]
    public void FrameBuildsBetweenMotionsHaveSceneIndependentAllocation( string gesture )
    {
        var small = Measure( gesture, 10, frames: true );
        var large = Measure( gesture, 10_000, frames: true );
        output.WriteLine( $"{gesture}: input plus 100 frame builds: {small} / {large} bytes" );
        var limit = gesture is "properties" or "boards" or "help" or "sessions" ? 512_000 : gesture == "grip" ? 1_000_000 : 2_000_000;
        Assert.True( large < limit, $"{gesture}: {large} bytes" );
        Assert.True( large <= small + 65_536, $"{gesture}: {small} bytes at 10 shapes; {large} at 10,000" );
    }

    /// <summary>The gesture with an arrow attached to the shape it works on, which follows it in the preview.</summary>
    private const string AttachedArrow = "+arrow";

    private static long Measure( string gesture, int count, bool frames = false )
    {
        var session = Session.Create( );
        var shapes = Shapes( gesture, count, session.Tools.StyleFor( Tool.Pen ) );
        gesture = gesture.Replace( AttachedArrow, "", StringComparison.Ordinal );
        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        Press( app, new( 200, 210 ) );
        app.Handle( new PointerButton( 0, new( 200, 210 ), MouseButton.Left, false, Modifiers.None ) );
        var start = new Point2( 200, 210 );
        if ( gesture == "rotate-all" )
        {
            app.Execute( CommandNames.SelectAllObjects );
        }

        if ( gesture is "rotate" or "rotate-all" )
        {
            start = app
                .Build( )
                .Single( node => node.Key.Owner == "selection:rotate" ).Bounds.Center;
        }
        else if ( gesture == "resize" )
        {
            start = new( 300, 250 );
        }
        else if ( gesture is "erase" or "erase-new-targets" )
        {
            app.Execute( CommandNames.EnterObjectEraserMode );
            start = new( 150, 220 );
        }
        else if ( gesture == "marquee" )
        {
            start = new( 100, 100 );
        }
        else if ( gesture is "slider" or "slider-all" or "rotation-property-all" )
        {
            if ( gesture is "slider-all" or "rotation-property-all" )
            {
                app.Execute( CommandNames.SelectAllObjects );
            }

            app.State.Surfaces.Push( new WidgetSurface( app.Widgets, "allocation-slider",
                gesture == "rotation-property-all"
                    ? new Slider( "rotation", "rotation", 0, -180, 180 )
                    : new Slider( "width", "width", 6, 1, 50, SliderCurve.Width ), new( 200, 100, 436, 140 ) ) );

            start = new( 280, 120 );
        }
        else if ( gesture == "typed-slider" )
        {
            app.Execute( CommandNames.EnterTextMode );
            Press( app, new( 500, 400 ) );
            app.Handle( new PointerButton( 0, new( 500, 400 ), MouseButton.Left, false, Modifiers.None ) );
            app.Handle( new TextCommit( 0, "draft", 0, 0 ) );
            app.State.Surfaces.Push( new WidgetSurface( app.Widgets, "allocation-slider", new Slider( "font", "fontSize", 20, 8, 200 ),
                new( 200, 100, 436, 140 ) ) );

            start = new( 280, 120 );
        }
        else if ( gesture == "grip" )
        {
            start = app
                .Build( )
                .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;
        }

        if ( gesture is "properties" or "boards" or "help" or "sessions" )
        {
            start = OpenPanel( app, gesture );
        }

        if ( gesture is "freeform-polygon" or "regular-polygon" )
        {
            app.Execute( gesture == "freeform-polygon" ? "enter_freeform_polygon_mode" : "enter_polygon_mode" );
            start = new( 350, 350 );
        }

        if ( gesture == "move-all" )
        {
            app.Execute( CommandNames.SelectAllObjects );
        }

        Press( app, start );
        var inputs = Enumerable
            .Range( 0, 100 )
            .Select( index => new PointerMoved( index, new( start.X + 20 + (gesture == "erase-new-targets" ? index * 10 : index % 2), start.Y + 10 ),
                PointerButtons.Left, Modifiers.None ) )
            .ToArray( );

        foreach ( var input in gesture == "erase-new-targets" ? inputs.Take( 0 ) : inputs.Take( 8 ) )
        {
            app.Handle( input );
            if ( frames )
            {
                app.Build( );
            }
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var input in inputs )
        {
            app.Handle( input );
            if ( frames )
            {
                app.Build( );
            }
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    /// <summary>The scene the gesture works on: the shape at (200, 200), and the others where the gesture needs them or far away.</summary>
    private static ImmutableArray<Shape> Shapes( string gesture, int count, Style style )
    {
        var shapes = Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Style = style,
                Placement =
                    new(
                        gesture == "rotate-all" ? new( 200 + index % 20 * 8, 200 + index / 20 % 20 * 8 ) :
                        index == 0 ? new( 200, 200 ) :
                        gesture == "erase-new-targets" ? new( 200 + index * 10, 200 ) : new( 20_000 + index * 200, 20_000 ), 0 ),
                Size = gesture == "erase-new-targets" ? new( 3, 50 ) : new( 100, 50 )
            } )
            .ToImmutableArray( );

        if ( !gesture.EndsWith( AttachedArrow, StringComparison.Ordinal ) )
        {
            return shapes;
        }

        return shapes.Add( new ArrowShape
        {
            Id = ShapeId.New( ),
            Style = style,
            Placement = new( new( 300, 225 ), 0 ),
            End = new( 200, 0 ),
            StartAttachment = shapes[0].Id
        } );
    }

    private static Point2 OpenPanel( InteractionController app, string panel )
    {
        app.Execute( panel switch
        {
            "properties" => "open_selection_properties",
            "boards" => "toggle_scene_list",
            "help" => "toggle_help",
            _ => "open_session_panel"
        } );

        // Properties hold sliders in their middle rows; their drags are measured in PanelAllocationTests, so this press is on the header.
        var owner = panel == "properties" ? "properties:header" : panel + ":panel";

        return app
            .Build( )
            .Single( node => node.Key.Owner == owner ).Bounds.Center;
    }

    private static void Press( InteractionController app, Point2 point ) =>
        app.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );
}
