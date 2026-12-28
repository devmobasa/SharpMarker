using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;

namespace Wayscriber.Services.Capture;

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
        var width = checked(( int ) Math.Ceiling( Math.Max( 1, bounds.Width ) * scale ));
        var height = checked(( int ) Math.Ceiling( Math.Max( 1, bounds.Height ) * scale ));
        var scene = Scene.Create( "Selection" ) with { Shapes = shapes };
        var viewport = new Viewport( new Size2( width / scale, height / scale ) ) { Pan = new( -bounds.Left, -bounds.Top ) };

        return DocumentRaster.Render( scene, Backdrop.Live, viewport, width, height, reader, context.AssetMetadata, antialiasing: antialiasing, stop: stop,
            colors: colors, pixelScale: scale );
    }
}
