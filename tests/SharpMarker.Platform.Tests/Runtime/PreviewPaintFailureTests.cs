using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// A preview the toolbar cannot paint cancels whatever holds the pointer, and the runtime carries out what the holder answers: a colour
/// picker holding it closes, and its colour copy still under way is told to stop, so the copy cannot replace the clipboard afterwards.
/// </summary>
[Collection( "Native environment" )]
public sealed class PreviewPaintFailureTests
{
    [Fact]
    public void APreviewThatCannotBePaintedStopsTheColourCopyOfThePickerHoldingThePointer( )
    {
        using var fixture = new RuntimeFixture( size: new( 800, 600 ), assets: _ => throw new IOException( "The image cannot be read." ) );
        var app = fixture.Controller;
        app.OpenColorPicker( );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        // The picker's copy stays under way: nothing here completes it.
        Click( fixture, Node( app, "picker:copy" ).Center );
        var copy = Assert.Single( Delivered( fixture ).OfType<ClipboardWrite>( ) );

        Press( fixture, Node( app, TestSurfaceNames.Picker ).Center );
        Assert.Equal( TestSurfaceNames.Picker, app.Router.Captured?.Value );

        // The next frame paints a preview whose image the asset reader cannot read.
        app.State.Surfaces.Push( new ImagePreviewSurface( ) );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );

        Assert.Null( app.Router.Captured );
        Assert.Single( Delivered( fixture ).OfType<CancelOperation>( ), cancel => cancel.Operation == copy.Operation );
    }

    private static IEnumerable<Effect> Delivered( RuntimeFixture fixture ) => fixture.Delivered.Select( delivered => delivered.Effect );

    private static Rect2 Node( InteractionController app, string owner ) => app
        .Build( )
        .Single( node => node.Key.Owner == owner )
        .Bounds;

    private static void Click( RuntimeFixture fixture, Point2 point )
    {
        fixture.Server.EnterPointer( ( int ) point.X, ( int ) point.Y );
        fixture.Server.LeftButton( true );
        fixture.Server.LeftButton( false );
        fixture.Pump( );
    }

    private static void Press( RuntimeFixture fixture, Point2 point )
    {
        fixture.Server.MovePointer( ( int ) point.X, ( int ) point.Y );
        fixture.Server.LeftButton( true );
        fixture.Pump( );
    }

    /// <summary>A document of one box whose preview replaces it with an image, as an image being placed shows it.</summary>
    private sealed class ImagePreviewSurface : ISurface
    {
        private readonly DisplayNode _document = Document( );

        public SurfaceId Id => new( "image-preview-proof" );

        public SurfaceTraits Traits => SurfaceTraits.None;

        public bool WantsKeys => false;

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public long? NextDeadline( long now ) => null;

        public Outcome Handle( InputEvent input ) => Outcome.Ignored;

        public void Build( DisplayListBuilder builder, LayoutContext layout ) => builder.Add( _document );

        private static DisplayNode Document( )
        {
            var box = new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100, 100 ), 0 ),
                Size = new( 60, 40 ),
                Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Pen )
            };

            var image = new ImageShape
            {
                Id = box.Id,
                Placement = box.Placement,
                Style = box.Style,
                Asset = new( new string( 'a', 64 ) ),
                Size = box.Size
            };

            var shapes = ImmutableArray.Create( new DisplayNode( new( NodeLayer.Document, "shape", 0, box.Id ), default, NodeSpace.World, box ) );
            var visual = new DocumentVisual( shapes, new ReplaceVisual( image ) );

            return new( new( NodeLayer.Document, "image-preview-proof", 0 ), default, NodeSpace.World, visual );
        }
    }
}
