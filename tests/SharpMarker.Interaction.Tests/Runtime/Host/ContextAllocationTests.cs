using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Right-click context changes allocate the same at 10 and 10,000 objects: no scene copy, index rebuild or scene-sized list.</summary>
public sealed class ContextAllocationTests( ITestOutputHelper output )
{
    [Fact]
    public void AlternatingObjectAndCanvasContextsHaveSceneIndependentAllocation( )
    {
        var small = Measure( 10 );
        var large = Measure( 10_000 );
        output.WriteLine( $"20 right-clicks with frame builds: {small} bytes at 10 shapes; {large} bytes at 10,000" );
        Assert.True( large <= small + 65_536, $"{small} bytes at 10 shapes; {large} at 10,000" );
    }

    private static long Measure( int count )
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
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 800 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        for ( var warm = 0; warm < 4; warm++ )
        {
            Cycle( app );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var round = 0; round < 10; round++ )
        {
            Cycle( app );
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    /// <summary>The object's left edge opens Properties; empty canvas far from the panel opens the menu.</summary>
    private static void Cycle( InteractionController app )
    {
        foreach ( var (point, surface) in new[] { (new Point2( 200, 225 ), "properties"), (new Point2( 900, 700 ), "menu") } )
        {
            app.Handle( new PointerButton( 0, point, MouseButton.Right, true, Modifiers.None ) );
            app.Handle( new PointerButton( 0, point, MouseButton.Right, false, Modifiers.None ) );
            app.Build( );
            Assert.Equal( surface, app.State.Surfaces.Items.Single( item => item.Traits.HasFlag( SurfaceTraits.Context ) )
                .Id.Value );
        }
    }
}
