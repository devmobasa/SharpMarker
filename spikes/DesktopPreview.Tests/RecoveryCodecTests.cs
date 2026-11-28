using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecoveryCodecTests
{
    [Fact]
    public void RecoveryEnvelopeHasBoundedAllocationOverheadAndDecodesTheOriginalUtf8( )
    {
        var drawing = CreateDrawing( );
        var snapshot = new PreviewRecoverySnapshot( 42, drawing, null, true );
        var portable = EncodePortable( drawing );
        var encoded = PreviewRecoveryCodec.Encode( snapshot );
        DecodePortable( portable );
        PreviewRecoveryCodec.Decode( encoded );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        EncodePortable( drawing );
        var portableEncodeBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        encoded = PreviewRecoveryCodec.Encode( snapshot );
        var recoveryEncodeBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        var maximumEncodeOverhead = ( long ) (encoded.Length * MaximumEncodeOverheadRatio) + MetadataAllocationBytes;
        Assert.InRange( recoveryEncodeBytes - portableEncodeBytes, 0, maximumEncodeOverhead );

        before = GC.GetAllocatedBytesForCurrentThread( );
        DecodePortable( portable );
        var portableDecodeBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        var restored = PreviewRecoveryCodec.Decode( encoded );
        var recoveryDecodeBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.InRange( recoveryDecodeBytes - portableDecodeBytes, -MetadataAllocationBytes, MetadataAllocationBytes );
        Assert.Equal( 42, restored.Revision );
        Assert.True( restored.HasChanges );
        Assert.Equal( drawing.Document.Active.Shapes, restored.Drawing.Document.Active.Shapes );
    }

    [Theory]
    [InlineData( "\"version\":1,\"version\":1" )]
    [InlineData( "\"version\":1,\"unknown\":1" )]
    public void DirectDrawingRangesKeepStrictEnvelopeValidation( string replacement )
    {
        var bytes = PreviewRecoveryCodec.Encode( new( 1, Session.Create( ), null, false ) );
        var invalid = Encoding.UTF8.GetString( bytes ).Replace( "\"version\":1", replacement, StringComparison.Ordinal );
        Assert.Throws<JsonException>( ( ) => PreviewRecoveryCodec.Decode( Encoding.UTF8.GetBytes( invalid ) ) );
    }

    /// <summary>The drawing alone, as the recovery envelope encodes it.</summary>
    private static byte[] EncodePortable( Session drawing ) => PreviewRecoveryCodec.EncodeDrawing( drawing, PortableAssetsDirectory, DateTimeOffset.UtcNow );

    private static Session DecodePortable( byte[] portable )
    {
        var decoded = SessionCodec.Decode( portable );
        using var stored = decoded.Value;

        Assert.NotNull( stored );

        return stored.Session;
    }

    private static Session CreateDrawing( )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, ShapeCount )
            .Select( index => ( Shape ) new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( index, index ), 0 ),
                Style = session.Tools.StyleFor( Tool.Text ),
                TextStyle = session.Tools.Text,
                Text = new( 'a', TextCharacters )
            } )
            .ToImmutableArray( );

        var scene = session.Document.Active with { Shapes = shapes };
        var index = session.Document.Scenes.IndexOf( session.Document.Active );
        var scenes = session.Document.Scenes.SetItem( index, scene );

        return session with { Document = session.Document with { Scenes = scenes } };
    }

    private const string PortableAssetsDirectory = "drawing.assets";

    private const int ShapeCount = 32;

    private const int TextCharacters = 8192;

    private const int MetadataAllocationBytes = 128 * 1024;

    private const double MaximumEncodeOverheadRatio = 2.5;
}
