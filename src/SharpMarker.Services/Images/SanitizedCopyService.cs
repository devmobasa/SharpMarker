using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Rendering.Painters;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Services.Images;

public sealed record SanitizedCopy( Session Session, IReadOnlyDictionary<AssetId, byte[]> Assets );

/// <summary>
/// Worker-owned flattening of the session as it is written, so a board that keeps its pages to itself is copied without them. Source values,
/// files and histories are never changed.
/// </summary>
public static class SanitizedCopyService
{
    public static SanitizedCopy Prepare( Session source, Size2 canvas, Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop,
        ReadOnlyMemory<byte>? font = null )
    {
        stop.ThrowIfCancellationRequested( );
        source = BoardEdits.Saved( source );
        var sourceBytes = new Dictionary<AssetId, ReadOnlyMemory<byte>?>( );

        ReadOnlyMemory<byte>? Read( AssetId id )
        {
            stop.ThrowIfCancellationRequested( );
            if ( !sourceBytes.TryGetValue( id, out var bytes ) )
            {
                bytes = assets( id );
                stop.ThrowIfCancellationRequested( );
                if ( bytes is { } encoded && RasterDecoder.Decode( encoded, stop ) is null )
                {
                    throw new InvalidOperationException( "Image could not be decoded — Retry or remove it before saving a sanitized copy" );
                }

                sourceBytes[id] = bytes;
            }

            return bytes;
        }

        var scenes = ImmutableArray.CreateBuilder<Scene>( );
        var metadata = ImmutableDictionary.CreateBuilder<AssetId, AssetInfo>( );
        var payloads = new Dictionary<AssetId, byte[]>( );
        using var text = new SkiaTextLayoutEngine( font );
        using var painter = new ShapePainter( text, stop: stop );
        var kinds = KindCatalog.Create( );
        foreach ( var scene in source.Document.Scenes )
        {
            stop.ThrowIfCancellationRequested( );
            var needed = scene.Shapes.SelectMany( shape => kinds
                .For( shape )
                .Inspect( shape, source.Document.Assets )
                .Assets );

            if ( scene.Background is ImageBackground image )
            {
                needed = needed.Append( image.Asset );
            }

            if ( needed
                .Distinct( )
                .Any( id => Read( id ) is null ) )
            {
                throw new InvalidOperationException( "Image missing — Retry or remove it before saving a sanitized copy" );
            }

            var backdrop = source.Document.BackdropOf( scene );
            var frame = Frame( scene, backdrop, canvas, painter, stop );
            var width = ( int ) MathF.Ceiling( frame.Width );
            var height = ( int ) MathF.Ceiling( frame.Height );
            if ( ( long ) width * height > 16_000_000 )
            {
                throw new InvalidOperationException( "Sanitized scene exceeds the 16 megapixel image limit" );
            }

            var viewport = new Viewport( new( width, height ) ) { Pan = new( -frame.Left, -frame.Top ) };
            var bytes = DocumentRaster.Render( scene, backdrop, viewport, width, height, Read,
                id => source.Document.Assets.GetValueOrDefault( id ), font, stop: stop );

            var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );
            metadata[id] = new( id, DomainTokens.ProtocolNames.ImagePng, width, height, bytes.Length );
            payloads[id] = bytes;
            scenes.Add( scene with
            {
                Background = new ImageBackground( id )
                {
                    Frame = new( frame.Left, frame.Top, frame.Left + width, frame.Top + height ),
                    Underlay = new( 0, 0, 0, 0 )
                },
                Shapes = [],
                NextCallout = 1,
                NextArrowLabel = 1
            } );
        }

        var flattened = source with
        {
            Info = source.Info with { Id = Guid.CreateVersion7( ), CreatedUtc = DateTimeOffset.UtcNow },
            Document = new( source.Document.Boards, scenes.ToImmutable( ), source.Document.ActiveScene, [], [], metadata.ToImmutable( ) ),
            Histories = scenes.ToImmutableDictionary( scene => scene.Id, _ => SceneHistory.Empty ),
            PageOffsets = ImmutableDictionary<SceneId, Vector2>.Empty
        };

        if ( !ImageSceneEdits.WithinBudget( flattened, kinds ) )
        {
            throw new InvalidOperationException( "Sanitized copy exceeds the image budget" );
        }

        stop.ThrowIfCancellationRequested( );

        return new( flattened, payloads );
    }

    private static Rect2 Frame( Scene scene, Backdrop backdrop, Size2 canvas, ShapePainter painter, CancellationToken stop )
    {
        var frame = new Rect2( 0, 0, canvas.Width, canvas.Height );
        if ( backdrop.Picture is { Frame: { } image } )
        {
            frame = frame.Union( image );
        }

        foreach ( var shape in scene.Shapes )
        {
            stop.ThrowIfCancellationRequested( );
            frame = frame.Union( painter.PaintedBounds( shape ) );
        }

        return new( MathF.Floor( frame.Left ), MathF.Floor( frame.Top ), MathF.Ceiling( frame.Right ), MathF.Ceiling( frame.Bottom ) );
    }
}
