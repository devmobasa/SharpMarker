using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>A pasted or captured image is read into one array and hashed once on its way from the clipboard to the disk.</summary>
public sealed class ImageCopyTests
{
    private const int ImageBytes = 4 * 1024 * 1024;

    [Fact]
    public void AHelpersLargeOutputIsKeptInOneArrayOfItsLength( )
    {
        var output = new byte[ImageBytes];
        Random.Shared.NextBytes( output );
        Drain( output );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var drained = Drain( output );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( output, drained );
        Assert.True( allocated < ImageBytes * 5L / 2, $"{allocated} bytes to read {ImageBytes}" );
    }

    [Fact]
    public void AnAdmittedImageKeepsItsArrayAndASaveNeitherCopiesNorHashesItAgain( )
    {
        var png = ScenePngBuilder.Padded( ImageBytes, 1 );
        var admitted = ImageImporter.Admit( png, TestContext.Current.CancellationToken );
        Assert.Same( png, admitted.Png );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        using var kept = RetainedAsset.FromBytes( admitted.Asset!, png );
        var keptBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        var foreign = png.ToArray( );
        before = GC.GetAllocatedBytesForCurrentThread( );
        using var copied = RetainedAsset.FromBytes( admitted.Asset!, foreign );
        var copiedBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.NotNull( kept );
        Assert.NotNull( copied );
        Assert.True( keptBytes < 4_096, $"{keptBytes} bytes to keep an admitted image" );
        Assert.True( copiedBytes >= ImageBytes, $"{copiedBytes} bytes to keep a caller's array" );
        Assert.Null( RetainedAsset.FromBytes( admitted.Asset! with { Bytes = 1 }, png ) );
    }

    private static byte[] Drain( byte[] output ) => ProcessRunner
        .DrainAsync( new MemoryStream( output, writable: false ), 32 * 1024 * 1024, CancellationToken.None )
        .GetAwaiter( )
        .GetResult( );
}
