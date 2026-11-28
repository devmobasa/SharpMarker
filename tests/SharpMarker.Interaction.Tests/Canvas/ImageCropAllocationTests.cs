using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ImageCropAllocationTests
{
    [Fact]
    public void CropMotionAndChangingChromeAllocateIndependentlyOfSceneSize( )
    {
        long Measure( int count )
        {
            var session = ImageEditingTests.ImageSession( );
            var image = session
                .Document.Scenes[0]
                .Shapes[0];

            var shapes = Enumerable
                .Range( 0, count )
                .Select( index => image with { Id = ShapeId.New( ), Placement = new( new( 300 + index * 1000, 250 ), 0 ) } )
                .ToImmutableArray( );

            session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
            var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), session );
            app.Execute( CommandNames.EnterSelectMode );
            app.Handle( new PointerButton( 0, new( 400, 300 ), MouseButton.Left, true, Modifiers.None ) );
            app.Handle( new PointerButton( 1, new( 400, 300 ), MouseButton.Left, false, Modifiers.None ) );
            app.Execute( CommandNames.CropImage );
            var handle = app
                .Build( )
                .Single( node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;

            app.Handle( new PointerButton( 0, handle, MouseButton.Left, true, Modifiers.None ) );
            for ( var index = 0; index < 8; index++ )
            {
                app.Handle( new PointerMoved( index, handle + new Vector2( 10 + index % 2, 10 ), PointerButtons.Left, Modifiers.None ) );
                app.Build( );
            }

            var start = GC.GetAllocatedBytesForCurrentThread( );
            for ( var index = 0; index < 100; index++ )
            {
                app.Handle( new PointerMoved( index, handle + new Vector2( 10 + index % 2, 10 ), PointerButtons.Left, Modifiers.None ) );
                app.Widgets.Tell( "Cropping " + index );
                app.Build( );
            }

            var bytes = GC.GetAllocatedBytesForCurrentThread( ) - start;
            app.Handle( new KeyEvent( 101, KeyCode.Enter, "", true, false, Modifiers.None ) );
            Assert.Single( app.State.Session.Histories[app.State.Scene.Id].Undo );
            Assert.NotEqual( shapes[0], app.State.Scene.Shapes[0] );
            Assert.Equal( shapes[1], app.State.Scene.Shapes[1] );

            return bytes;
        }

        var small = Measure( 10 );
        var large = Measure( 10_000 );
        Assert.True( large < 1_000_000 && large <= small + 65_536, $"Crop plus chrome frames: {small}/{large} bytes" );
    }
}
