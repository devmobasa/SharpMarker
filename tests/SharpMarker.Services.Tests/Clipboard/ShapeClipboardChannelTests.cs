using System.Runtime.Versioning;
using SharpMarker.Domain;
using SharpMarker.Services.Clipboard;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
[Collection( ReceivedCommandSocketCollection.Name )]
public sealed class ShapeClipboardChannelTests
{
    /// <summary>
    /// How long a step may wait for another before the test gives up. It only stops a hang: the assertions do not depend on it, and a loaded
    /// machine can take seconds to schedule a thread.
    /// </summary>
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds( 30 );

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ConcurrentCopiesSerializePublicationAndLeaveTheNewestFallback( )
    {
        using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo text/plain; else echo original; fi\n" );
        using var writer = new StandInTool( "exit 1\n" );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        var first = Selection( );
        var second = Selection( );
        var encodes = 0;
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ), encode: ( content, stop ) =>
        {
            if ( Interlocked.Increment( ref encodes ) == 1 )
            {
                entered.Set( );
                Assert.True( release.Wait( Guard, stop ) );
            }

            return ShapeClipboardCodec.Encode( content, stop );
        } )
        { CopyWaiting = ( ) => waiting.TrySetResult( ) };

        var older = CopyOnItsOwnThread( channel, first );
        Assert.True( entered.Wait( Guard, TestContext.Current.CancellationToken ) );
        Task<bool>? newer = null;
        try
        {
            using var canceled = new CancellationTokenSource( );
            canceled.Cancel( );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => channel.CopyAsync( second, canceled.Token ) );
            newer = Task.Run( ( ) => channel.CopyAsync( second, TestContext.Current.CancellationToken ) );
            await waiting.Task.WaitAsync( Guard, TestContext.Current.CancellationToken );
            Assert.False( newer.IsCompleted );
            Assert.Equal( 1, Volatile.Read( ref encodes ) );
        }
        finally
        {
            release.Set( );
            await older;
        }

        await newer!;
        Assert.Same( second, (await channel.ReadAsync( TestContext.Current.CancellationToken )).Shapes );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task FailedPublishingUsesLocalShapesOnlyUntilTheExternalClipboardChanges( )
    {
        using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo text/plain; else cat \"$0.value\"; fi\n" );
        using var writer = new StandInTool( "exit 1\n" );
        File.WriteAllText( reader.Path + ".value", "original" );
        var service = new ClipboardService( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path );
        var channel = new ShapeClipboardChannel( service );
        var source = Selection( );
        Assert.False( await channel.CopyAsync( source, TestContext.Current.CancellationToken ) );
        var same = await channel.ReadAsync( TestContext.Current.CancellationToken );
        Assert.Same( source, same.Shapes );

        File.WriteAllText( reader.Path + ".value", "changed" );
        var changed = await channel.ReadAsync( TestContext.Current.CancellationToken );
        Assert.Null( changed.Shapes );
        Assert.Null( changed.Failure );
        Assert.Equal( "changed", System.Text.Encoding.UTF8.GetString( changed.Other!.Bytes ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ShapesCopiedWithoutTheClipboardHelpersPasteInsideWayscriber( )
    {
        const string Missing = "/nonexistent-wayscriber-test-helper";
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: Missing, writer: Missing ) );
        var source = Selection( );
        Assert.False( await channel.CopyAsync( source, TestContext.Current.CancellationToken ) );

        var read = await channel.ReadAsync( TestContext.Current.CancellationToken );

        Assert.Same( source, read.Shapes );
        Assert.Null( read.Failure );
    }

    /// <summary>
    /// The reader fails on an empty clipboard, with this message. The shapes paste while it stays empty, and no longer once something is
    /// copied in another application.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ShapesThatCouldNotBePublishedOverAnEmptyClipboardPasteUntilItIsFilled( )
    {
        using var reader = new StandInTool( "if [ ! -e \"$0.value\" ]; then echo 'Nothing is copied' >&2; exit 1; fi\n" +
                                             "if [ \"$1\" = --list-types ]; then echo text/plain; else cat \"$0.value\"; fi\n" );
        using var writer = new StandInTool( "exit 1\n" );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ) );
        var source = Selection( );
        Assert.False( await channel.CopyAsync( source, TestContext.Current.CancellationToken ) );

        var empty = await channel.ReadAsync( TestContext.Current.CancellationToken );
        File.WriteAllText( reader.Path + ".value", "newer" );
        var filled = await channel.ReadAsync( TestContext.Current.CancellationToken );

        Assert.Same( source, empty.Shapes );
        Assert.Null( filled.Shapes );
        Assert.Equal( "newer", System.Text.Encoding.UTF8.GetString( filled.Other!.Bytes ) );
    }

    /// <summary>A look that failed says nothing about the clipboard, so two failures alike do not count as the same contents.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AClipboardThatCannotBeReadNeverGivesTheLocalShapes( )
    {
        using var reader = new StandInTool( "echo 'Failed to connect to a Wayland server' >&2\nexit 1\n" );
        using var writer = new StandInTool( "exit 1\n" );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ) );
        Assert.False( await channel.CopyAsync( Selection( ), TestContext.Current.CancellationToken ) );

        var read = await channel.ReadAsync( TestContext.Current.CancellationToken );

        Assert.Null( read.Shapes );
        Assert.NotNull( read.Failure );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AnotherProcessCanReadTheSystemPayloadWithoutAnyLocalClipboard( )
    {
        using var tool = new StandInTool( "if [ \"$1\" = --list-types ]; then echo application/x-wayscriber-shapes; " + "else cat \"$0.value\"; fi\n" );
        var source = Selection( );
        File.WriteAllBytes( tool.Path + ".value", ShapeClipboardCodec.Encode( source, TestContext.Current.CancellationToken ) );
        var receiver = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: tool.Path ) );
        var read = await receiver.ReadAsync( TestContext.Current.CancellationToken );
        Assert.Null( read.Failure?.Format( UiText.English ) );
        Assert.Equal( source.Instance, read.Shapes!.Instance );
        Assert.Equal( source.Shapes, read.Shapes.Shapes );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task FallbackDetectsClipboardChangesBeyondTheFirstFourKilobytes( )
    {
        using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo text/plain; else cat \"$0.value\"; fi\n" );
        using var writer = new StandInTool( "exit 1\n" );
        var prefix = new string( 'a', 8192 );
        File.WriteAllText( reader.Path + ".value", prefix + "original" );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ) );
        Assert.False( await channel.CopyAsync( Selection( ), TestContext.Current.CancellationToken ) );
        File.WriteAllText( reader.Path + ".value", prefix + "changed" );
        Assert.Null( (await channel.ReadAsync( TestContext.Current.CancellationToken )).Shapes );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task SuccessfulCopyDoesNotWaitForASlowClipboardFingerprint( )
    {
        using var reader = new StandInTool( "touch \"$0.called\"\nsleep 2\necho text/plain\n" );
        using var writer = new StandInTool( "cat >/dev/null\n" );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ) );
        Assert.True( await channel.CopyAsync( Selection( ), TestContext.Current.CancellationToken ) );
        Assert.False( File.Exists( reader.Path + ".called" ), "A successful publication must not ask the external clipboard for a fingerprint." );
    }

    [Fact]
    public async Task ManyCompressedSixteenMegapixelImagesCannotOutliveThePasteDeadline( )
    {
        var png = ScenePngBuilder.Image( 4000, 4000, PngColor.Rgb, ( _, _ ) => SkiaSharp.SKColors.White );
        Assert.NotNull( SharpMarker.Services.Images.ImageImporter.Admit( png, TestContext.Current.CancellationToken )
            .Asset );

        var id = Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) );
        var payload = System.Text.Json.Nodes.JsonNode.Parse( ShapeClipboardCodec.Encode( Selection( ), TestContext.Current.CancellationToken ) )!;
        var images = new System.Text.Json.Nodes.JsonArray( );
        for ( var index = 0; index < 16; index++ )
        {
            images.Add( new System.Text.Json.Nodes.JsonObject
            {
                ["id"] = id,
                ["mediaType"] = "image/png",
                ["width"] = 4000,
                ["height"] = 4000,
                ["data"] = Convert.ToBase64String( png )
            } );
        }

        payload["assets"] = images;
        var bytes = System.Text.Encoding.UTF8.GetBytes( payload.ToJsonString( new System.Text.Json.JsonSerializerOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        } ) );

        Assert.True( bytes.Length <= ShapeClipboardCodec.MaximumBytes, $"Compressed fixture {bytes.Length} bytes, PNG {png.Length} bytes" );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );

        // A thread of its own ends the deadline: CancelAfter's timer runs on the thread pool, which a busy test process can starve until the
        // decode has finished.
        var ending = new Thread( ( ) =>
        {
            Thread.Sleep( 10 );
            deadline.Cancel( );
        } )
        { IsBackground = true };

        ending.Start( );
        var elapsed = System.Diagnostics.Stopwatch.StartNew( );
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => Task.Run( ( ) =>
            {
                var decoded = ShapeClipboardCodec.Decode( bytes, deadline.Token );
                Assert.Fail( "Decode ignored the deadline: assets=" +
                             decoded.Value?.Assets.Length +
                             ", canceled=" +
                             deadline.IsCancellationRequested +
                             ", error=" +
                             decoded.Failure?.Format( UiText.English ) );
            }, TestContext.Current.CancellationToken ) );

            Assert.True( elapsed.Elapsed < TimeSpan.FromSeconds( 3 ), elapsed.Elapsed.ToString( ) );
        }
        finally
        {
            // The deadline is disposed on return; its thread must have used it first.
            ending.Join( );
        }
    }

    /// <summary>
    /// Starts a copy on a thread of its own, so its blocking encoder neither waits for nor holds a thread-pool thread that other tests need.
    /// </summary>
    private static Task<bool> CopyOnItsOwnThread( ShapeClipboardChannel channel, ShapeClipboardContent content )
    {
        var stop = TestContext.Current.CancellationToken;
        var started = Task.Factory.StartNew( ( ) => channel.CopyAsync( content, stop ), stop, TaskCreationOptions.LongRunning, TaskScheduler.Default );

        return started.Unwrap( );
    }

    private static ShapeClipboardContent Selection( ) => new( Guid.NewGuid( ), 1, [
        new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 10, 20 ), 0 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ),
            Size = new( 50, 40 )
        }
    ], [] );
}
