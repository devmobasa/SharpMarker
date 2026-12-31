using System.Collections.Immutable;
using System.Security.Cryptography;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;
using Wayscriber.Rendering.Painters;
using DomainTokens = global::Wayscriber.Domain;

namespace Wayscriber.Services.Images;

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
        var scenes = ImmutableArray.CreateBuilder<Scene>( );
        var metadata = ImmutableDictionary.CreateBuilder<AssetId, AssetInfo>( );
        var payloads = new Dictionary<AssetId, byte[]>( );
        using var text = new SkiaTextLayoutEngine( font );
        using var painter = new ShapePainter( text, stop: stop );
        var kinds = KindCatalog.Create( );
        var remainingUses = new Dictionary<AssetId, int>( );
        var sceneAssets = CollectSceneAssets( source.Document, kinds, remainingUses, stop );
        var decodedPixels = new Dictionary<AssetId, RasterPixels>( );
        for ( var index = 0; index < source.Document.Scenes.Length; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            var scene = source.Document.Scenes[index];
            var needed = sceneAssets[index];
            EnsureSceneAssets( needed, assets, decodedPixels, stop );

            var backdrop = source.Document.BackdropOf( scene );
            var frame = Frame( scene, backdrop, canvas, painter, stop );
            var width = ( int ) MathF.Ceiling( frame.Width );
            var height = ( int ) MathF.Ceiling( frame.Height );
            if ( ( long ) width * height > 16_000_000 )
            {
                throw new InvalidOperationException( "Sanitized scene exceeds the 16 megapixel image limit" );
            }

            var viewport = new Viewport( new( width, height ) ) { Pan = new( -frame.Left, -frame.Top ) };
            var bytes = DocumentRaster.Render( scene, backdrop, viewport, width, height, _ => null,
                id => source.Document.Assets.GetValueOrDefault( id ), font, stop: stop,
                lent: id => decodedPixels.TryGetValue( id, out var pixels ) ? pixels : null );

            ReleaseSceneAssets( needed, remainingUses, decodedPixels );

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

    private static List<HashSet<AssetId>> CollectSceneAssets( Document document, ShapeKindRegistry kinds, Dictionary<AssetId, int> remainingUses,
        CancellationToken stop )
    {
        var perScene = new List<HashSet<AssetId>>( document.Scenes.Length );
        foreach ( var scene in document.Scenes )
        {
            stop.ThrowIfCancellationRequested( );
            var referenced = new HashSet<AssetId>( );
            foreach ( var shape in scene.Shapes )
            {
                foreach ( var asset in kinds
                             .For( shape )
                             .Inspect( shape, document.Assets )
                             .Assets )
                {
                    referenced.Add( asset );
                }
            }

            if ( scene.Background is ImageBackground image )
            {
                referenced.Add( image.Asset );
            }

            foreach ( var asset in referenced )
            {
                remainingUses[asset] = remainingUses.GetValueOrDefault( asset ) + 1;
            }

            perScene.Add( referenced );
        }

        return perScene;
    }

    private static void EnsureSceneAssets( HashSet<AssetId> needed, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Dictionary<AssetId, RasterPixels> decodedPixels, CancellationToken stop )
    {
        foreach ( var id in needed )
        {
            stop.ThrowIfCancellationRequested( );
            if ( decodedPixels.ContainsKey( id ) )
            {
                continue;
            }

            var bytes = assets( id );
            stop.ThrowIfCancellationRequested( );
            if ( bytes is not { } encoded )
            {
                throw new InvalidOperationException( "Image missing — Retry or remove it before saving a sanitized copy" );
            }

            var pixels = RasterDecoder.Decode( encoded, stop );
            if ( pixels is not { } decoded )
            {
                throw new InvalidOperationException( "Image could not be decoded — Retry or remove it before saving a sanitized copy" );
            }

            decodedPixels[id] = decoded;
        }
    }

    private static void ReleaseSceneAssets( HashSet<AssetId> needed, Dictionary<AssetId, int> remainingUses,
        Dictionary<AssetId, RasterPixels> decodedPixels )
    {
        foreach ( var asset in needed )
        {
            var left = remainingUses[asset] - 1;
            if ( left <= 0 )
            {
                remainingUses.Remove( asset );
                decodedPixels.Remove( asset );
            }
            else
            {
                remainingUses[asset] = left;
            }
        }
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
