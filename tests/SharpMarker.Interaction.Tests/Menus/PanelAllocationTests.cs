using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The interactive paths of the grouped Properties panel and the redesigned menu allocate the same with 10 and 10,000 objects:
/// hovering icon buttons (with their tooltips), dragging an inline slider, scrolling by rows and hovering menu rows. Each input is
/// followed by a clock tick and a full frame build, so the limits include the rest of the chrome.
/// </summary>
public sealed class PanelAllocationTests( ITestOutputHelper output )
{
    [Theory]
    [InlineData( "properties-hover", 1_000_000 )]
    [InlineData( "properties-slider", 2_000_000 )]
    [InlineData( "properties-scroll", 1_000_000 )]
    [InlineData( "menu-hover", 1_000_000 )]
    public void OneHundredPanelInputsWithFrameBuildsHaveSceneIndependentAllocation( string path, long limit )
    {
        var small = Measure( path, 10 );
        var large = Measure( path, 10_000 );
        output.WriteLine( $"{path}: 100 inputs with frame builds: {small} bytes at 10 shapes; {large} at 10,000" );
        Assert.True( large < limit, $"{path}: {large} bytes" );
        Assert.True( large <= small + 65_536, $"{path}: {small} bytes at 10 shapes; {large} at 10,000" );
    }

    private static long Measure( string path, int count )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Style = session.Tools.StyleFor( Tool.Pen ),
                Placement = new( index == 0 ? new( 200, 200 ) : new( 20_000 + index * 200, 20_000 ), 0 ),
                Size = new( 100, 50 )
            } )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
        var time = new ManualTimeProvider( );
        var app = new InteractionController( new AppConfig( ), time, new TestTextLayout( ), new( 1000, 640 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        Click( app, new( 200, 225 ), MouseButton.Left );
        var inputs = path == "menu-hover" ? MenuInputs( app ) : PropertyInputs( app, path );
        foreach ( var input in inputs.Take( 8 ) )
        {
            Send( app, time, input );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var input in inputs )
        {
            Send( app, time, input );
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    private static void Send( InteractionController app, ManualTimeProvider time, InputEvent input )
    {
        time.Advance( TimeSpan.FromMilliseconds( 40 ) );
        app.Handle( input );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        app.Build( );
    }

    /// <summary>Hover alternates between two icon buttons, or drags the width slider, or scrolls the rows down and back.</summary>
    private static InputEvent[] PropertyInputs( InteractionController app, string path )
    {
        Click( app, new( 200, 225 ), MouseButton.Right );
        var nodes = app.Build( );

        Point2 Center( string owner ) => nodes.Single( node => node.Key.Owner == owner ).Bounds.Center;

        if ( path == "properties-hover" )
        {
            var first = Center( "properties:rotate_selection_counterclockwise" );
            var second = Center( "properties:reset_selection_rotation" );

            return
            [
                .. Enumerable
                    .Range( 0, 100 )
                    .Select( index => ( InputEvent ) new PointerMoved( index, index % 2 == 0 ? first : second, PointerButtons.None, Modifiers.None ) )
            ];
        }

        if ( path == "properties-scroll" )
        {
            var middle = Center( "properties:header" );

            return
            [
                .. Enumerable
                    .Range( 0, 100 )
                    .Select( index =>
                        ( InputEvent ) new Scrolled( index, middle, ScrollAxis.Vertical, index % 20 < 10 ? -1 : 1, ScrollSource.Wheel, Modifiers.None ) )
            ];
        }

        var width = nodes.Single( node => node.Key.Owner == "properties:width" );
        var visual = Assert.IsType<WidgetVisual>( width.Payload ).Slider!;

        var track = Slider.Track( width.Bounds, inline: true );
        var knob = new Point2( track.Left + visual.Fraction * track.Width, track.Top );
        app.Handle( new PointerButton( 0, knob, MouseButton.Left, true, Modifiers.None ) );

        return
        [
            .. Enumerable
                .Range( 0, 100 )
                .Select( index => ( InputEvent ) new PointerMoved( index, new( knob.X + 10 + index % 7, knob.Y ), PointerButtons.Left, Modifiers.None ) )
        ];
    }

    private static InputEvent[] MenuInputs( InteractionController app )
    {
        Click( app, new( 600, 120 ), MouseButton.Right );
        var rows = app
            .Build( )
            .Where( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Kind: WidgetKind.Command } )
            .ToArray( );

        return
        [
            .. Enumerable
                .Range( 0, 100 )
                .Select( index => ( InputEvent ) new PointerMoved( index, rows[index % 4 + 3].Bounds.Center, PointerButtons.None, Modifiers.None ) )
        ];
    }

    private static void Click( InteractionController app, Point2 point, MouseButton button )
    {
        app.Handle( new PointerButton( 0, point, button, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, point, button, false, Modifiers.None ) );
    }
}
