using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PolygonAllocationTests
{
    [Fact]
    public void MultiPolygonSidesPreviewHidesTheObsoleteFrameAndHasSceneIndependentMotion( )
    {
        static long Measure( int count )
        {
            var session = Session.Create( );
            var points = PolygonGeneratorGeometry.Regular( new( 0, 0, 60, 60 ), 5 );
            var shapes = Enumerable
                .Range( 0, count )
                .Select( index => ( Shape ) new PolygonShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 220 + index % 20, 250 + index / 20 ), 0 ),
                    Style = session.Tools.StyleFor( Tool.Polygon ),
                    Generator = new( PolygonGeneratorKind.Regular, 5 ),
                    Vertices = points
                } )
                .ToImmutableArray( );

            session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
            var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), session );
            app.Execute( CommandNames.EnterSelectMode );
            app.Execute( CommandNames.SelectAllObjects );
            app.Build( );
            app.State.Surfaces.Push( new WidgetSurface( app.Widgets, "polygon-sides", new Slider( "sides", "sides", 5, 3, 12 ), new( 300, 150, 432, 194 ) ) );
            app.Handle( new PointerButton( 0, new( 342, 186 ), MouseButton.Left, true, Modifiers.None ) );
            Assert.DoesNotContain( app.Build( ), node => node.Key.Owner.StartsWith( "selection:", StringComparison.Ordinal ) );
            for ( var index = 0; index < 8; index++ )
            {
                app.Handle( new PointerMoved( index, new( 360 + index % 2, 186 ), PointerButtons.Left, Modifiers.None ) );
                app.Build( );
            }

            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var index = 0; index < 100; index++ )
            {
                app.Handle( new PointerMoved( index, new( 360 + index % 2, 186 ), PointerButtons.Left, Modifiers.None ) );
                app.Widgets.Tell( "Sides preview " + index );
                app.Build( );
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
            app.Handle( new PointerButton( 101, new( 360, 186 ), MouseButton.Left, false, Modifiers.None ) );
            Assert.Contains( app.Build( ), node => node.Key.Owner.StartsWith( "selection:", StringComparison.Ordinal ) );
            Assert.Equal( count, app.State.Scene.Shapes.Length );
            Assert.All( app.State.Scene.Shapes, shape => Assert.Equal( 6, Assert.IsType<PolygonShape>( shape )
                .Vertices.Length ) );

            return allocated;
        }

        var small = Measure( 10 );
        var large = Measure( 10_000 );
        Assert.True( large < 2_000_000 && large <= small + 65_536, $"Sides motion plus frames: {small} / {large} bytes" );
    }
}
