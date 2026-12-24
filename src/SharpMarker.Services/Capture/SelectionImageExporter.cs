using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

public static class SelectionImageExporter
{
    public static byte[] Render( ImmutableArray<Shape> shapes, IReadOnlyDictionary<AssetId, AssetInfo> assets, Func<AssetId, ReadOnlyMemory<byte>?> reader,
        float scale, bool antialiasing = true, CancellationToken stop = default, InkColors? colors = null )
    {
        stop.ThrowIfCancellationRequested( );
        if ( shapes.IsDefaultOrEmpty || !float.IsFinite( scale ) || scale <= 0 )
        {
            throw new ArgumentException( "Select objects to copy as an image" );
        }

        var kinds = KindCatalog.Create( );
        if ( shapes
            .SelectMany( shape => kinds
                .For( shape )
                .Inspect( shape, assets )
                .Assets )
            .Any( id => reader( id ) is null ) )
        {
            throw new IOException( "Cannot copy selection image: an image is unavailable" );
        }

        using var layout = new SkiaTextLayoutEngine( );
        var context = new ShapeContext( layout, id => assets.GetValueOrDefault( id ) );
        var bounds = kinds.SelectionBounds( shapes, context )!.Value.Inflate( shapes.Max( shape => shape.Style.Width ) + 2 );
        var size = new Size2( Math.Max( 1, bounds.Width ), Math.Max( 1, bounds.Height ) );
        var scene = Scene.Create( "Selection" ) with { Shapes = shapes };
        var viewport = new Viewport( size ) { Pan = new( -bounds.Left, -bounds.Top ) };

        return DocumentRaster.Render( scene, Backdrop.Live, viewport, checked(( int ) Math.Ceiling( size.Width * scale )),
            checked(( int ) Math.Ceiling( size.Height * scale )), reader, context.AssetMetadata, antialiasing: antialiasing, stop: stop, colors: colors );
    }
}
