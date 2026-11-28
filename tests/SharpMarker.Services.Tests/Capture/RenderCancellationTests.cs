using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>Cancellation must reach the renderer once it is painting, not only the checks before and after it.</summary>
public sealed class RenderCancellationTests
{
    private const int ImageCount = 12;

    [Fact]
    public async Task ExportCanceledDuringTheFirstImageRenderReadsNoFurtherImages( )
    {
        var images = new ImageScene( ImageCount );
        var scene = Scene.Create( "Images", new BoardBackground( new( 255, 255, 255, 255 ) ) ) with { Shapes = images.Shapes };

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => new ExportPreparationService( ).PrepareAsync( scene,
            Backdrop.Of( BoardLook.Transparent, scene.Background ), new( new( 100, 50 ) ), new( 100, 50, 1, null, null ), images.Metadata, images.Read, false,
            images.Stop ) );

        images.AssertCanceledDuringTheFirstImageRender( );
    }

    [Fact]
    public void SelectionImageCanceledDuringTheFirstImageRenderReadsNoFurtherImages( )
    {
        var images = new ImageScene( ImageCount );

        Assert.ThrowsAny<OperationCanceledException>( ( ) =>
            SelectionImageExporter.Render( images.Shapes, images.Metadata, images.Read, 1, stop: images.Stop ) );

        images.AssertCanceledDuringTheFirstImageRender( );
    }

    /// <summary>
    /// Image objects whose reader cancels when the renderer asks again for an image that the admission check already read.
    /// By then every image has been admitted and painting has started; at most one more read may follow the cancellation.
    /// </summary>
    private sealed class ImageScene
    {
        private readonly CancellationTokenSource _stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );

        private readonly Dictionary<AssetId, byte[]> _payloads = [];

        private readonly HashSet<AssetId> _admitted = [];

        private int _readsAfterCancellation;

        public ImageScene( int count )
        {
            var shapes = ImmutableArray.CreateBuilder<Shape>( );
            var metadata = ImmutableDictionary.CreateBuilder<AssetId, AssetInfo>( );
            for ( var index = 0; index < count; index++ )
            {
                var shade = ( byte ) (index * 16);
                var png = ScenePngBuilder.Image( 4, 4, PngColor.Rgb, ( _, _ ) => new( shade, 30, 60 ) );
                var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
                _payloads[id] = png;
                metadata[id] = new( id, "image/png", 4, 4, png.Length );
                shapes.Add( new ImageShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 2 + index * 3, 2 ), 0 ),
                    Style = ToolSettings
                        .Create( )
                        .StyleFor( Tool.Image ),
                    Asset = id,
                    Size = new( 40, 40 )
                } );
            }

            Shapes = shapes.ToImmutable( );
            Metadata = metadata.ToImmutable( );
        }

        public ImmutableArray<Shape> Shapes { get; }

        public ImmutableDictionary<AssetId, AssetInfo> Metadata { get; }

        public CancellationToken Stop => _stop.Token;

        public ReadOnlyMemory<byte>? Read( AssetId id )
        {
            if ( _stop.IsCancellationRequested )
            {
                _readsAfterCancellation++;
            }
            else if ( !_admitted.Add( id ) )
            {
                _stop.Cancel( );
            }

            return _payloads[id];
        }

        public void AssertCanceledDuringTheFirstImageRender( )
        {
            Assert.Equal( _payloads.Count, _admitted.Count );
            Assert.True( _stop.IsCancellationRequested, "The renderer never read an admitted image." );
            Assert.InRange( _readsAfterCancellation, 0, 1 );
        }
    }
}
