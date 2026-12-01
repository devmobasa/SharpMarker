using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.Services.Tests;

public sealed class ShapeClipboardTests
{
    [Fact]
    public void SessionShapeGeometryRoundTripsWithoutIncludingOtherScenesOrHistory( )
    {
        var shape = Rectangle( ) with { Locked = true };
        var source = new ShapeClipboardContent( Guid.NewGuid( ), 7, [shape], [] );
        var bytes = ShapeClipboardCodec.Encode( source, TestContext.Current.CancellationToken );
        var result = ShapeClipboardCodec.Decode( bytes, TestContext.Current.CancellationToken );

        Assert.Null( result.Failure?.Format( UiText.English ) );
        Assert.NotNull( result.Value );
        Assert.Equal( source.Instance, result.Value.Instance );
        Assert.Equal( 7, result.Value.Generation );
        Assert.Equal( shape, Assert.Single( result.Value.Shapes ) );
        Assert.DoesNotContain( "history", System.Text.Encoding.UTF8.GetString( bytes ) );
    }

    [Theory]
    [InlineData( "kind", "another.application" )]
    [InlineData( "schemaVersion", "2" )]
    [InlineData( "shape", "bad" )]
    [InlineData( "geometry", "bad" )]
    public void InvalidPayloadCannotProduceAnyPastedShapes( string field, string value )
    {
        var bytes = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [Rectangle( )], [] ), TestContext.Current.CancellationToken );
        var json = JsonNode.Parse( bytes )!;
        if ( field == "shape" )
        {
            json["shapes"]![0]!["id"] = Guid.Empty.ToString( );
        }
        else if ( field == "geometry" )
        {
            json["shapes"]![0]!["geometry"] = new string( '0', 64 );
        }
        else
        {
            json[field] = field == "schemaVersion" ? JsonValue.Create( int.Parse( value ) ) : JsonValue.Create( value );
        }

        var decoded = ShapeClipboardCodec.Decode( System.Text.Encoding.UTF8.GetBytes( json.ToJsonString( ) ), TestContext.Current.CancellationToken );
        Assert.Null( decoded.Value );
        Assert.False( string.IsNullOrWhiteSpace( decoded.Failure?.Format( UiText.English ) ) );
    }

    [Fact]
    public void AnEmbeddedImageRequiresBytesMatchingItsHashAndMetadata( )
    {
        var bytes = "not the original"u8.ToArray( );
        var id = new AssetId( new string( 'a', 64 ) );
        var asset = new ClipboardAsset( new( id, "image/png", 32, 32, bytes.Length ), bytes );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Asset = id,
            Size = new( 32, 32 )
        };

        Assert.Throws<ArgumentException>( ( ) => ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [image], [asset] ),
            TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public void OversizedAndTruncatedPayloadsAreRefusedBeforeAnyShapeIsReturned( )
    {
        Assert.Null( ShapeClipboardCodec.Decode( new byte[ShapeClipboardCodec.MaximumBytes + 1], TestContext.Current.CancellationToken )
            .Value );

        Assert.Null( ShapeClipboardCodec.Decode( "{\"kind\":"u8, TestContext.Current.CancellationToken )
            .Value );
    }

    [Fact]
    public void ImageAssetsTravelWithTheSelectionAndInvalidBytesCannotMasqueradeAsAnImage( )
    {
        var bytes = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ImageScenes", "alpha-grid.png" ) );
        var admitted = SharpMarker.Services.Images.ImageImporter.Admit( bytes, CancellationToken.None );
        var asset = Assert.IsType<AssetInfo>( admitted.Asset );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 30 ), 0 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Asset = asset.Id,
            Size = new( 100, 60 )
        };

        var encoded = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [image], [new( asset, admitted.Png! )] ), TestContext.Current.CancellationToken );
        var decoded = ShapeClipboardCodec.Decode( encoded, TestContext.Current.CancellationToken );
        Assert.Null( decoded.Failure?.Format( UiText.English ) );
        Assert.Equal( admitted.Png, Assert
            .Single( decoded.Value!.Assets )
            .Bytes.ToArray( ) );

        Assert.Equal( image, Assert.Single( decoded.Value.Shapes ) );

        var broken = "invalid image"u8.ToArray( );
        var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( broken ) ) );
        var invalid = new ClipboardAsset( new( id, "image/png", 100, 60, broken.Length ), broken );
        Assert.Throws<ArgumentException>( ( ) => ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [image with { Asset = id }], [invalid] ),
            TestContext.Current.CancellationToken ) );
    }

    [Fact]
    public void GeometryIsStoredOnceWhenStylesDifferAndNoLongStrokePointsAreDuplicated( )
    {
        var points = Enumerable
            .Range( 0, 500 )
            .Select( index => new Point2( index, index % 31 ) )
            .ToImmutableArray( );

        var first = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Points = points
        };

        var second = first with { Id = ShapeId.New( ), Style = first.Style with { Width = 12 } };
        var bytes = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [first, second], [] ), TestContext.Current.CancellationToken );
        var json = JsonNode.Parse( bytes )!;
        Assert.Single( json["geometryPool"]!.AsObject( ) );
        Assert.Equal( 2, ShapeClipboardCodec.Decode( bytes, TestContext.Current.CancellationToken )
            .Value!.Shapes.Length );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void ExactlyOneLocalCopiedFileCanBeImportedButRemoteAndMultipleUrisAreRefused( )
    {
        var path = Path.Combine( AppContext.BaseDirectory, "Fixtures", "ImageScenes", "alpha-grid.png" );
        var uri = new Uri( path ).AbsoluteUri;
        var copied = ClipboardImage.Read( new( "text/uri-list", System.Text.Encoding.UTF8.GetBytes( "# copied file\r\n" + uri + "\r\n" ) ),
            TestContext.Current.CancellationToken );

        Assert.NotNull( copied.Asset );
        Assert.NotNull( copied.Png );
        foreach ( var text in new[] { "https://example.test/image.png", uri + "\n" + uri } )
        {
            var refused = ClipboardImage.Read( new( "text/uri-list", System.Text.Encoding.UTF8.GetBytes( text ) ), TestContext.Current.CancellationToken );
            Assert.Null( refused.Asset );
            Assert.Contains( "exactly one local", refused.Failure?.Format( UiText.English ) );
        }
    }

    [Fact]
    public void ASelectionAboveTenThousandShapesIsRefusedBeforePublishing( )
    {
        var shapes = Enumerable
            .Range( 0, 10_001 )
            .Select( _ => ( Shape ) Rectangle( ) )
            .ToImmutableArray( );

        Assert.Throws<ArgumentException>( ( ) => ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, shapes, [] ), TestContext.Current.CancellationToken ) );
    }

    private static RectangleShape Rectangle( ) => new( )
    {
        Id = ShapeId.New( ),
        Style = ToolSettings
            .Create( )
            .StyleFor( Tool.Pen ),
        Placement = new( new( 30, 40 ), 0.3f ),
        Size = new( 80, 50 )
    };
}
