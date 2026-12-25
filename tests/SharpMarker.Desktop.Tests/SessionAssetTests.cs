using System.Collections.Immutable;
using System.Security.Cryptography;
using SharpMarker.Domain;

namespace SharpMarker.Desktop.Tests;

public sealed class SessionAssetTests
{
    [Fact]
    public void RecoveryCodecAdmitsSharedAssetMetadata( )
    {
        var (drawing, _) = ImageDrawing( );

        var encoded = PreviewRecoveryCodec.Encode( new( 1, drawing, null, true ) );
        var decoded = PreviewRecoveryCodec.Decode( encoded );

        Assert.Equal( drawing.Document.Assets, decoded.Drawing.Document.Assets );
        Assert.Equal( drawing.Document.Active.Background, decoded.Drawing.Document.Active.Background );
    }

    internal static (Session Drawing, Dictionary<AssetId, byte[]> Assets) ImageDrawing( )
    {
        byte[] bytes = [1, 2, 3, 4];
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );
        var drawing = Session.Create( );
        var page = Scene.Create( "Picture", new ImageBackground( id ) { Frame = new( 0, 0, 1, 1 ) }, BoardId.Whiteboard );
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( id, new( id, "image/png", 1, 1, bytes.Length ) );
        var document = (drawing.Document with { Scenes = [page, drawing.Document.Active], Assets = assets }).Activate( page.Id );

        return (drawing with { Document = document, Histories = drawing.Histories.Add( page.Id, SceneHistory.Empty ) }, new( ) { [id] = bytes });
    }
}
