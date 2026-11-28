using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class ResizePreviewTests
{
    [Theory]
    [InlineData( "polygon", "vertex:1", 1 )]
    [InlineData( "polygon", "nw", 2 )]
    [InlineData( "parallelogram", "skew", 2 )]
    [InlineData( "rectangle", "nw", 1 )]
    [InlineData( "rotated", "se", 2 )]
    [InlineData( "text", "nw", 1 )]
    [InlineData( "text", "w", 2 )]
    [InlineData( "text", "n", 1 )]
    [InlineData( "stroke", "se", 2 )]
    [InlineData( "group", "se", 1 )]
    [InlineData( "locked-group", "nw", 2 )]
    [InlineData( "mixed-rotation", "nw", 2 )]
    [InlineData( "common-rotation", "se", 2 )]
    [InlineData( "shift", "se", 2 )]
    [InlineData( "callout", "radius", 2 )]
    [InlineData( "endpoint", "end", 1 )]
    [InlineData( "curved-arrow", "bend", 1 )]
    [InlineData( "curved-arrow", "bend", 2 )]
    public void PaintedResizePreviewEqualsTheCommittedDocument( string item, string handle, int scale )
    {
        using var text = new SkiaTextLayoutEngine( File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory,
            "Fixtures", "ExportBaseline", "LiberationSans-Regular.ttf" ) ) );

        using var painter = new ShapePainter( text );
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Pen );
        Shape shape = item switch
        {
            "polygon" or "parallelogram" => new PolygonShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 230, 210 ), 0.4f ),
                Style = style with { Fill = new Rgba( 30, 80, 150 ) },
                Generator = new( item == "polygon" ? PolygonGeneratorKind.Freeform : PolygonGeneratorKind.Parallelogram, Skew: 20 ),
                Vertices = [new( 20, 0 ), new( 100, 0 ), new( 80, 65 ), new( 0, 65 )]
            },
            "text" => new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 240, 200 ), 0.3f ),
                Style = style,
                Text = "office café",
                TextStyle = new( "Sans", 24 )
            },
            "stroke" => new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 200 ), 0.4f ),
                Style = style,
                Points = [new( 0, 0 ), new( 70, 30 ), new( 100, 80 )]
            },
            "callout" => new CalloutShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 220, 220 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Callout ),
                Radius = 28,
                Number = 1
            },
            "curved-arrow" => new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 200 ), 0.3f ),
                Style = style,
                End = new( 120, 30 ),
                ArrowStyle = ArrowStyle.Curved,
                Heads = ArrowHeads.Both,
                Bend = 0.25f,
                Label = 2
            },
            "endpoint" => new LineShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 200 ), 0.3f ),
                Style = style,
                Start = default,
                End = new( 90, 40 )
            },
            _ => new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 200, 200 ), item is "rotated" or "mixed-rotation" ? 0.55f : item == "common-rotation" ? 0.9f : 0 ),
                Style = style,
                Size = new( 100, 65 )
            }
        };

        var shapes = ImmutableArray.Create( shape );
        if ( item is "group" or "locked-group" or "mixed-rotation" or "common-rotation" )
        {
            shapes = shapes.Add( new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 360, 240 ), item == "common-rotation" ? 0.9f : 0.2f ),
                Style = style,
                Size = new( 100, 55 ),
                Locked = item == "locked-group"
            } );
        }

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes, NextCallout = 2 }] } };
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        var grip = app
            .Build( )
            .Single( node => node.Key.Owner == "selection:" + handle ).Bounds.Center;

        var point = new Point2( grip.X + (handle.Contains( 'w' ) ? -35 : 35), grip.Y + (handle.Contains( 'n' ) ? -22 : 22) );
        app.Handle( new PointerButton( 0, grip, MouseButton.Left, true, Modifiers.None ) );
        var mods = item == "shift" ? Modifiers.Shift : Modifiers.None;
        app.Handle( new PointerMoved( 1, point, PointerButtons.Left, mods ) );
        var preview = app
            .Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        var resize = Assert.IsType<ResizeVisual>( preview.Preview );
        Assert.Equal(
            item is "endpoint" or "callout" or "curved-arrow" || handle is "vertex:1" or "skew" ? ResizeMode.KindHandle :
            item is "group" or "locked-group" or "mixed-rotation" or "common-rotation" ? ResizeMode.Group : ResizeMode.SingleShape, resize.Mode );

        Assert.Equal(
            resize.Mode == ResizeMode.SingleShape ? ResizeSpace.ShapeLocal : item == "common-rotation" ? ResizeSpace.SelectionAxes : ResizeSpace.SceneWorld,
            resize.Space );

        if ( item == "locked-group" )
        {
            Assert.Single( resize.Targets );
            Assert.Equal( 2, resize.Anchors.Count );
        }

        using var before = new SKBitmap( 800 * scale, 600 * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        using ( var canvas = new SKCanvas( before ) )
        {
            canvas.Clear( SKColors.Transparent );
            painter.PaintDocument( canvas, preview, app.State.Viewport, scale: scale );
        }

        app.Handle( new PointerButton( 2, point, MouseButton.Left, false, mods ) );
        var committed = app
            .Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        Assert.Null( committed.Preview );
        Assert.NotEqual( shape, app.State.Scene.Shapes[0] );
        if ( item == "shift" )
        {
            var rectangle = Assert.IsType<RectangleShape>( app.State.Scene.Shapes[0] );
            Assert.Equal( 100f / 65, rectangle.Size.Width / rectangle.Size.Height, 3 );
        }

        if ( item == "callout" )
        {
            Assert.NotEqual( 28, Assert.IsType<CalloutShape>( app.State.Scene.Shapes[0] )
                .Radius );
        }

        using var after = new SKBitmap( before.Info );
        using ( var canvas = new SKCanvas( after ) )
        {
            canvas.Clear( SKColors.Transparent );
            painter.PaintDocument( canvas, committed, app.State.Viewport, scale: scale );
        }

        Assert.True( before
            .Bytes.AsSpan( )
            .SequenceEqual( after.Bytes ), "The displayed preview must exactly match the committed pixels." );

        Assert.Contains( before.Bytes, channel => channel > 0 );
        if ( item == "locked-group" )
        {
            Assert.Same( shapes[1], app.State.Scene.Shapes[1] );
        }

        if ( resize.Mode == ResizeMode.SingleShape )
        {
            var kinds = app.State.Kinds;
            var current = app.State.Scene.Shapes[0];
            var local = kinds
                .For( current )
                .LocalBounds( current, app.State.ShapeContext );

            var anchor = resize.Anchors[shape.Id];
            var fixedBefore = anchor.LocalToWorld.Transform( anchor.FixedLocalPoint );

            Point2 Fixed( Rect2 box ) => anchor.FixedAnchor switch
            {
                ResizeAnchor.BottomRight => new( box.Right, box.Bottom ),
                ResizeAnchor.TopLeft => new( box.Left, box.Top ),
                ResizeAnchor.Right => new( box.Right, box.Center.Y ),
                ResizeAnchor.Bottom => new( box.Center.X, box.Bottom ),
                _ => throw new InvalidOperationException( "Unexpected fixture anchor." )
            };

            var fixedAfter = current
                .Placement.Transform( local )
                .Transform( Fixed( local ) );

            Assert.Equal( fixedBefore.X, fixedAfter.X, 3 );
            Assert.Equal( fixedBefore.Y, fixedAfter.Y, 3 );
        }
    }
}
