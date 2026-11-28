using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class RotationPreviewTests
{
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void PaintedGroupRotationEqualsCommitWithChangingStatusAndLockedTargets( int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = ScenePngBuilder.Image( 32, 32, PngColor.Rgba, ( _, _ ) => new( 30, 110, 190 ) );
        using var painter = new SharpMarker.Rendering.Painters.ShapePainter( text, _ => image );
        var session = Session.Create( );
        var shapes = MixedDamageTests
            .MixedShapes( )
            .Where( shape => shape is not RedactionShape )
            .ToImmutableArray( );

        var locked = shapes[0] with { Locked = true };
        shapes = shapes.SetItem( 0, locked );
        session = session with
        {
            Document = session.Document with
            {
                Scenes = [session.Document.Scenes[0] with { Shapes = shapes }],
                Assets = session.Document.Assets.Add( new( new string( 'a', 64 ) ),
                    new( new( new string( 'a', 64 ) ), "image/png", 32, 32, image.Length ) )
            }
        };

        Assert.Empty( DocumentValidator.Validate( session.Document, SharpMarker.Domain.Kinds.KindCatalog.Create( ) ) );
        var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        var handle = app
            .Build( )
            .Single( node => node.Key.Owner == "selection:rotate" ).Bounds.Center;

        var pointer = new Point2( handle.X + 180, handle.Y + 100 );
        app.Handle( new PointerButton( 0, handle, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 1, pointer, PointerButtons.Left, Modifiers.None ) );
        var frame = app.Build( );
        var preview = frame
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        var rotation = Assert.IsType<RotateVisual>( preview.Preview );
        Assert.DoesNotContain( locked.Id, rotation.Targets );
        Assert.Same( locked, rotation.Resolve( locked ) );
        Assert.Contains( frame, node => node.Key.Owner == TestNodeNames.Status );
        using var before = new SKBitmap( 800 * scale, 600 * scale, SKColorType.Bgra8888, SKAlphaType.Premul );
        using ( var canvas = new SKCanvas( before ) )
        {
            canvas.Clear( SKColors.Transparent );
            painter.PaintDocument( canvas, preview, app.State.Viewport, scale: scale );
        }

        app.Handle( new PointerButton( 2, pointer, MouseButton.Left, false, Modifiers.None ) );
        var committed = app
            .Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        Assert.Null( committed.Preview );
        Assert.Same( locked, app.State.Scene.Shapes[0] );
        Assert.NotEqual( shapes[1], app.State.Scene.Shapes[1] );
        using var after = new SKBitmap( before.Info );
        using ( var canvas = new SKCanvas( after ) )
        {
            canvas.Clear( SKColors.Transparent );
            painter.PaintDocument( canvas, committed, app.State.Viewport, scale: scale );
        }

        Assert.True( before
            .Bytes.AsSpan( )
            .SequenceEqual( after.Bytes ), "Rotation preview and commit must have identical pixels." );

        Assert.Contains( before.Bytes, value => value > 0 );
        app.Execute( CommandNames.Undo );
        Assert.Equal( shapes, app.State.Scene.Shapes );
    }
}
