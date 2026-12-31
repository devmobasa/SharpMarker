using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Rendering;
using Wayscriber.Services.Clipboard;
using Wayscriber.Services.Images;
using Wayscriber.Services.Processes;
using Wayscriber.Services.Wire;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed class FastClipboardAndImportTests
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ParallelPdfImportCommitsPagesInStrictOrderAndDeletesPerPageFiles( )
    {
        var pngs = Enumerable.Range( 1, 6 )
            .Select( page => ScenePngBuilder.Image( 16, 16, PngColor.Rgba, ( _, _ ) => new SKColor( ( byte ) (page * 30), 40, 80, 255 ) ) )
            .ToArray( );

        var expectedHashes = pngs.Select( png => HashOf( png ).Sha256Hex ).ToArray( );
        var twoEntered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var waiting = 0;
        var active = 0;
        var peakActive = 0;
        var prefixes = new ConcurrentBag<string>( );
        var runner = new FakePdfRunner( 6, async ( page, prefix, stop ) =>
        {
            UpdatePeak( ref peakActive, Interlocked.Increment( ref active ) );
            prefixes.Add( Path.GetFileName( prefix ) );
            try
            {
                if ( page is 1 or 2 )
                {
                    if ( Interlocked.Increment( ref waiting ) == 2 )
                    {
                        twoEntered.TrySetResult( );
                    }

                    await twoEntered.Task
                        .WaitAsync( TimeSpan.FromSeconds( 10 ), stop )
                        .ConfigureAwait( false );
                }

                await WritePageAsync( prefix, pngs[page - 1], stop )
                    .ConfigureAwait( false );

                return new( 0, [], string.Empty );
            }
            finally
            {
                Interlocked.Decrement( ref active );
            }
        } );

        var progress = new List<(int Done, int Total)>( );
        var result = await new PdfImportService( runner ).ImportAsync( "/tmp/sample.pdf", 72, 10, long.MaxValue,
            ( done, total ) => progress.Add( (done, total) ), Stop );

        Assert.Null( result.Failure );
        Assert.Equal( 0, result.LeftOut );
        Assert.Equal( 6, result.Pages.Count );
        Assert.True( peakActive >= 2, $"Expected parallel page renders, saw peak {peakActive}." );
        Assert.Equal( expectedHashes, result.Pages.Select( page => page.Asset!.Id.Sha256Hex ) );
        Assert.Equal( [(1, 6), (2, 6), (3, 6), (4, 6), (5, 6), (6, 6)], progress );
        Assert.Equal( ["page-1", "page-2", "page-3", "page-4", "page-5", "page-6"], prefixes.OrderBy( name => name, StringComparer.Ordinal ) );
    }

    [Fact]
    public async Task ParallelPdfImportCutsOffAtExactByteBudgetAndCancelsRemainingWorkers( )
    {
        var pagePng = ScenePngBuilder.Image( 24, 24, PngColor.Rgba, ( x, y ) => new SKColor( ( byte ) (x * 8), ( byte ) (y * 8), 100, 255 ) );
        var cancelledLaterPage = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var runner = new FakePdfRunner( 6, async ( page, prefix, stop ) =>
        {
            if ( page >= 4 )
            {
                await WaitForCancellationAsync( cancelledLaterPage, stop )
                    .ConfigureAwait( false );
            }

            await WritePageAsync( prefix, pagePng, stop )
                .ConfigureAwait( false );

            return new( 0, [], string.Empty );
        } );

        var progress = new List<int>( );
        var result = await new PdfImportService( runner ).ImportAsync( "/tmp/budget.pdf", 72, 10, ( long ) pagePng.Length * 2,
            ( done, _ ) => progress.Add( done ), Stop );

        Assert.Null( result.Failure );
        Assert.Equal( 2, result.Pages.Count );
        Assert.Equal( 4, result.LeftOut );
        Assert.Equal( [1, 2], progress );
        await cancelledLaterPage.Task.WaitAsync( TimeSpan.FromSeconds( 10 ), Stop );
    }

    [Fact]
    public async Task ParallelPdfImportPreservesFirstPageFailureAndCancelsOnCallerStop( )
    {
        var pagePng = ScenePngBuilder.Image( 12, 12, PngColor.Rgba, ( _, _ ) => SKColors.Teal );
        var pageThreeFailed = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var failureRunner = new FakePdfRunner( 4, async ( page, prefix, stop ) =>
        {
            if ( page == 1 )
            {
                await WritePageAsync( prefix, pagePng, stop )
                    .ConfigureAwait( false );

                return new( 0, [], string.Empty );
            }

            if ( page == 3 )
            {
                pageThreeFailed.TrySetResult( );

                return new( 1, [], "damaged stream" );
            }

            if ( page == 2 )
            {
                await pageThreeFailed.Task
                    .WaitAsync( TimeSpan.FromSeconds( 10 ), stop )
                    .ConfigureAwait( false );

                return new( 1, [], "Incorrect password" );
            }

            return new( 0, [], string.Empty );
        } );

        var failed = await new PdfImportService( failureRunner ).ImportAsync( "/tmp/fail.pdf", 72, 10, long.MaxValue, null, Stop );
        Assert.Empty( failed.Pages );
        Assert.Equal( "This PDF is password protected", failed.Failure?.Format( UiText.English ) );

        using var callerStop = CancellationTokenSource.CreateLinkedTokenSource( Stop );
        var workerCanceled = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var cancelRunner = new FakePdfRunner( 4, async ( page, prefix, stop ) =>
        {
            if ( page == 1 )
            {
                await WritePageAsync( prefix, pagePng, stop )
                    .ConfigureAwait( false );

                return new( 0, [], string.Empty );
            }

            await WaitForCancellationAsync( workerCanceled, stop )
                .ConfigureAwait( false );

            return new( 0, [], string.Empty );
        } );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => new PdfImportService( cancelRunner ).ImportAsync(
            "/tmp/cancel.pdf", 72, 10, long.MaxValue, ( _, _ ) => callerStop.Cancel( ), callerStop.Token ) );

        await workerCanceled.Task.WaitAsync( TimeSpan.FromSeconds( 10 ), Stop );
    }

    [Fact]
    public void TryReadIdentityReadsValidEnvelopeAndRejectsMalformedOrUnsupportedPayloads( )
    {
        var source = Selection( Guid.NewGuid( ), 42 );
        var encoded = ShapeClipboardCodec.Encode( source, Stop );
        var padded = " \r\n\t"u8.ToArray( ).Concat( encoded ).ToArray( );

        Assert.True( ShapeClipboardCodec.TryReadIdentity( padded, out var instance, out var generation ) );
        Assert.Equal( source.Instance, instance );
        Assert.Equal( 42, generation );

        var wrongKind = JsonNode.Parse( encoded )!;
        wrongKind["kind"] = "other.shapes";
        Assert.False( ShapeClipboardCodec.TryReadIdentity( Encoding.UTF8.GetBytes( wrongKind.ToJsonString( ) ), out _, out _ ) );

        var wrongVersion = JsonNode.Parse( encoded )!;
        wrongVersion["schemaVersion"] = 2;
        Assert.False( ShapeClipboardCodec.TryReadIdentity( Encoding.UTF8.GetBytes( wrongVersion.ToJsonString( ) ), out _, out _ ) );

        var emptyGuid = JsonNode.Parse( encoded )!;
        emptyGuid["instanceId"] = Guid.Empty.ToString( );
        Assert.False( ShapeClipboardCodec.TryReadIdentity( Encoding.UTF8.GetBytes( emptyGuid.ToJsonString( ) ), out _, out _ ) );

        Assert.False( ShapeClipboardCodec.TryReadIdentity( encoded[..^5], out _, out _ ) );
        Assert.False( ShapeClipboardCodec.TryReadIdentity( [.. encoded, ( byte ) '{'], out _, out _ ) );
        Assert.False( ShapeClipboardCodec.TryReadIdentity( [], out _, out _ ) );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    [Trait( "Category", "Linux" )]
    public async Task SameInstancePublishedPasteSkipsFullDecodeWhileTamperedOrExternalPayloadsStillFail( )
    {
        using var writer = new StandInTool( "cat > \"$0.bytes\"\n" );
        using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo application/x-wayscriber-shapes; " +
                                            "else cat \"$0.value\"; fi\n" );
        var clipboard = new ClipboardService( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path );
        var channel = new ShapeClipboardChannel( clipboard );
        var source = Selection( Guid.NewGuid( ), 3 );
        Assert.True( await channel.CopyAsync( source, Stop ) );

        // Valid JSON envelope with matching identity, but intentionally invalid asset/shape payloads that full Decode would reject.
        var envelope = JsonNode.Parse( File.ReadAllBytes( writer.Path + ".bytes" ) )!;
        envelope["assets"] = new JsonArray
        {
            new JsonObject
            {
                ["id"] = new string( '0', 64 ),
                ["mediaType"] = "image/png",
                ["width"] = 1,
                ["height"] = 1,
                ["data"] = "not-valid-base64!!!"
            }
        };

        var matchingFastBytes = Encoding.UTF8.GetBytes( envelope.ToJsonString( ) );
        File.WriteAllBytes( reader.Path + ".value", matchingFastBytes );

        var fast = await channel.ReadAsync( Stop );

        Assert.Null( fast.Failure );
        Assert.Same( source, fast.Shapes );

        // Truncated JSON with matching prefix falls back to Decode and fails.
        File.WriteAllBytes( reader.Path + ".value", matchingFastBytes[..^10] );
        var truncated = await channel.ReadAsync( Stop );
        Assert.Null( truncated.Shapes );
        Assert.NotNull( truncated.Failure );

        // Different instance channel falls back to full Decode and rejects the tampered payload.
        File.WriteAllBytes( reader.Path + ".value", matchingFastBytes );
        var otherChannel = new ShapeClipboardChannel( clipboard );
        var external = await otherChannel.ReadAsync( Stop );
        Assert.Null( external.Shapes );
        Assert.NotNull( external.Failure );

        // Custom decode hook is still preserved even when local is published.
        var customDecodeCalled = false;
        var hookedChannel = new ShapeClipboardChannel( clipboard, decode: ( _, _ ) =>
        {
            customDecodeCalled = true;

            return new( source, null );
        } );

        Assert.True( await hookedChannel.CopyAsync( source, Stop ) );
        var hooked = await hookedChannel.ReadAsync( Stop );
        Assert.True( customDecodeCalled );
        Assert.Same( source, hooked.Shapes );
    }

    [Fact]
    public void AdmittedImageTrustRequiresExactMetadataAndFullArrayWhileUntrustedCopiesStillValidate( )
    {
        var png = ScenePngBuilder.Image( 16, 12, PngColor.Rgba, ( _, _ ) => SKColors.CornflowerBlue );
        var admitted = ImageImporter.Admit( png, Stop );
        var info = Assert.IsType<AssetInfo>( admitted.Asset );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings.Create( ).StyleFor( Tool.Image ),
            Asset = info.Id,
            Size = new( 16, 12 )
        };

        Assert.True( AdmittedImages.Matches( admitted.Png!, info ) );
        Assert.False( AdmittedImages.Matches( admitted.Png!.ToArray( ), info ) );
        Assert.False( AdmittedImages.Matches( admitted.Png!, info with { Width = 17 } ) );
        Assert.False( AdmittedImages.Matches( admitted.Png!, info with { Height = 13 } ) );
        Assert.False( AdmittedImages.Matches( admitted.Png!, info with { MediaType = "image/jpeg" } ) );
        Assert.False( AdmittedImages.Matches( admitted.Png!, info with { Bytes = info.Bytes - 1 } ) );

        var encoded = ShapeClipboardCodec.Encode( new( Guid.NewGuid( ), 1, [image], [new( info, admitted.Png! )] ), Stop );
        Assert.NotNull( ShapeClipboardCodec.Decode( encoded, Stop ).Value );

        Assert.Throws<ArgumentException>( ( ) => ShapeClipboardCodec.Encode(
            new( Guid.NewGuid( ), 1, [image], [new( info with { Width = 99 }, admitted.Png! )] ), Stop ) );

        Assert.Throws<ArgumentException>( ( ) => ShapeClipboardCodec.Encode(
            new( Guid.NewGuid( ), 1, [image], [new( info with { MediaType = "image/jpeg" }, admitted.Png! )] ), Stop ) );

        Assert.Throws<ArgumentException>( ( ) => ShapeClipboardCodec.Encode(
            new( Guid.NewGuid( ), 1, [image], [new( info, admitted.Png.AsMemory( 0, admitted.Png!.Length - 1 ) )] ), Stop ) );

        var tamperedJson = JsonNode.Parse( encoded )!;
        tamperedJson["assets"]![0]!["width"] = 99;
        var decoded = ShapeClipboardCodec.Decode( Encoding.UTF8.GetBytes( tamperedJson.ToJsonString( ) ), Stop );
        Assert.Null( decoded.Value );
        Assert.NotNull( decoded.Failure );
    }

    [Fact]
    public void SinglePassPngAdmissionRejectsCorruptCrcTrailingBytesAndUnsupportedChunks( )
    {
        var valid = ScenePngBuilder.Image( 16, 16, PngColor.Rgba, ( _, _ ) => SKColors.Orange );
        var badIdat = valid.ToArray( );
        var idatOffset = badIdat.AsSpan( ).IndexOf( "IDAT"u8 );
        badIdat[idatOffset + 5] ^= 0xFF;
        Assert.Equal( "Image not added: the PNG file is damaged or invalid", ImageImporter.Admit( badIdat, Stop ).Failure?.Format( UiText.English ) );

        var trailing = ( byte[] ) [.. valid, 0x00];
        Assert.Equal( "Image not added: the PNG file is damaged or invalid", ImageImporter.Admit( trailing, Stop ).Failure?.Format( UiText.English ) );

        var notPng = new byte[40];
        Assert.Equal( "Image not added: choose a PNG file", ImageImporter.Admit( notPng, Stop ).Failure?.Format( UiText.English ) );

        var header = valid[8..33];
        var unknownCritical = BuildChunk( "ABCD", [] );
        var iend = BuildChunk( "IEND", [] );
        var withCritical = ( byte[] ) [.. valid[..33], .. unknownCritical, .. valid[33..]];
        Assert.Equal( "Image not added: this PNG encoding is not supported", ImageImporter.Admit( withCritical, Stop ).Failure?.Format( UiText.English ) );

        var noIdat = ( byte[] ) [.. valid[..8], .. header, .. iend];
        Assert.Equal( "Image not added: the PNG file is incomplete", ImageImporter.Admit( noIdat, Stop ).Failure?.Format( UiText.English ) );
    }

    [Fact]
    public void SanitizedCopyDecodesEachSharedAssetOnceAndMatchesRenderedOutput( )
    {
        var pngA = ScenePngBuilder.Image( 16, 16, PngColor.Rgba, ( _, _ ) => SKColors.Red );
        var pngB = ScenePngBuilder.Image( 16, 16, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        var pngC = ScenePngBuilder.Image( 16, 16, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        var idA = HashOf( pngA );
        var idB = HashOf( pngB );
        var idC = HashOf( pngC );

        var source = Session.Create( );
        var shapeStyle = source.Tools.StyleFor( Tool.Image );
        var scene0 = source.Document.Scenes[0] with
        {
            Background = new ImageBackground( idA ) { Frame = new( 0, 0, 16, 16 ) },
            Shapes = [new ImageShape { Id = ShapeId.New( ), Placement = new( new( 2, 2 ), 0 ), Style = shapeStyle, Asset = idB, Size = new( 8, 8 ) }]
        };

        var scene1 = scene0 with
        {
            Id = SceneId.New( ),
            Name = "Page 2",
            Background = new ImageBackground( idB ) { Frame = new( 0, 0, 16, 16 ) },
            Shapes = [new ImageShape { Id = ShapeId.New( ), Placement = new( new( 4, 4 ), 0 ), Style = shapeStyle, Asset = idC, Size = new( 8, 8 ) }]
        };

        var scene2 = scene0 with
        {
            Id = SceneId.New( ),
            Name = "Page 3",
            Background = new InheritBackground( ),
            Shapes = [new ImageShape { Id = ShapeId.New( ), Placement = new( new( 1, 1 ), 0 ), Style = shapeStyle, Asset = idA, Size = new( 10, 10 ) }]
        };

        source = source with
        {
            Document = source.Document with
            {
                Scenes = [scene0, scene1, scene2],
                Assets = source.Document.Assets
                    .Add( idA, new( idA, "image/png", 16, 16, pngA.Length ) )
                    .Add( idB, new( idB, "image/png", 16, 16, pngB.Length ) )
                    .Add( idC, new( idC, "image/png", 16, 16, pngC.Length ) )
            }
        };

        var raw = new Dictionary<AssetId, byte[]> { [idA] = pngA, [idB] = pngB, [idC] = pngC };
        var reads = new Dictionary<AssetId, int>( );

        ReadOnlyMemory<byte>? Fetch( AssetId id )
        {
            reads[id] = reads.GetValueOrDefault( id ) + 1;

            return raw.TryGetValue( id, out var bytes ) ? bytes : null;
        }

        var copy = SanitizedCopyService.Prepare( source, new( 16, 16 ), Fetch, Stop );

        Assert.Equal( 1, reads[idA] );
        Assert.Equal( 1, reads[idB] );
        Assert.Equal( 1, reads[idC] );
        Assert.Equal( 3, copy.Session.Document.Scenes.Length );

        for ( var index = 0; index < 3; index++ )
        {
            var originalScene = source.Document.Scenes[index];
            var flattenedScene = copy.Session.Document.Scenes[index];
            var background = Assert.IsType<ImageBackground>( flattenedScene.Background );
            var frame = background.Frame!.Value;
            using var actual = SKBitmap.Decode( copy.Assets[background.Asset] );
            var viewport = new Viewport( new( frame.Width, frame.Height ) ) { Pan = new( -frame.Left, -frame.Top ) };
            var expectedBytes = DocumentRaster.Render( originalScene, source.Document.BackdropOf( originalScene ), viewport, actual.Width, actual.Height,
                id => raw.TryGetValue( id, out var data ) ? data : null, id => source.Document.Assets.GetValueOrDefault( id ), stop: Stop );

            using var expected = SKBitmap.Decode( expectedBytes );
            Assert.Equal( expected.Bytes, actual.Bytes );
        }
    }

    private static Task WritePageAsync( string prefix, byte[] png, CancellationToken stop ) =>
        File.WriteAllBytesAsync( prefix + ".png", png, stop );

    private static AssetId HashOf( byte[] bytes ) => new( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );

    private static async Task WaitForCancellationAsync( TaskCompletionSource observed, CancellationToken stop )
    {
        try
        {
            await Task
                .Delay( TimeSpan.FromSeconds( 30 ), stop )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException )
        {
            observed.TrySetResult( );

            throw;
        }
    }

    private static void UpdatePeak( ref int peak, int candidate )
    {
        var current = Volatile.Read( ref peak );
        while ( candidate > current )
        {
            var observed = Interlocked.CompareExchange( ref peak, candidate, current );
            if ( observed == current )
            {
                return;
            }

            current = observed;
        }
    }

    private static ShapeClipboardContent Selection( Guid instance, long generation ) => new( instance, generation, [
        new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 10, 20 ), 0 ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle ),
            Size = new( 40, 30 )
        }
    ], [] );

    private static byte[] BuildChunk( string type, byte[] data )
    {
        var body = ( byte[] ) [.. Encoding.ASCII.GetBytes( type ), .. data];
        var chunk = new byte[data.Length + 12];
        BinaryPrimitives.WriteUInt32BigEndian( chunk, ( uint ) data.Length );
        body.CopyTo( chunk, 4 );
        BinaryPrimitives.WriteUInt32BigEndian( chunk.AsSpan( 8 + data.Length ), IndependentCrc( body ) );

        return chunk;
    }

    private static uint IndependentCrc( byte[] bytes )
    {
        using var buffer = new MemoryStream( );
        using ( var gzip = new GZipStream( buffer, CompressionLevel.Fastest, leaveOpen: true ) )
        {
            gzip.Write( bytes );
        }

        return BinaryPrimitives.ReadUInt32LittleEndian( buffer
            .GetBuffer( )
            .AsSpan( ( int ) buffer.Length - 8 ) );
    }

    private sealed class FakePdfRunner( int pages, Func<int, string, CancellationToken, Task<ProcessResult>> render ) : IProcessRunner
    {
        public Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
            CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
            IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
        {
            if ( executable == PdfImportService.Information )
            {
                var lines = string.Join( '\n', Enumerable
                    .Range( 1, pages )
                    .Select( page => $"Page {page,4} size: 612 x 792 pts" ) );

                return Task.FromResult( new ProcessResult( 0, Encoding.UTF8.GetBytes( lines ), string.Empty ) );
            }

            var pageIndex = Array.IndexOf( [.. arguments], "-f" );
            var number = int.Parse( arguments[pageIndex + 1], CultureInfo.InvariantCulture );
            var prefix = arguments[^1];

            return render( number, prefix, cancellationToken );
        }
    }
}
