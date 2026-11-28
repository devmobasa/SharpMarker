using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ImageDecodeTests
{
    [AvaloniaFact]
    public async Task DueRetryWaitsForTheBusyObjectSlotWithoutPolling( )
    {
        var time = new ReadinessTestTime( );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", CanvasExportTests.Png( ) ) };
        using var session = new PreviewSession( time, shapeClipboard: clipboard );
        session.Resize( new( 320, 240 ), 1 );
        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;
        var asset = Assert.Single( session.ImageAssets ).Key;
        session.Apply( Outcome.With( new InstallObjectPixels( asset, null, true ) ) );
        session.Render( );
        var policy = session.Controller.State.Operations;
        Assert.True( policy.Admit( OperationSlot.ObjectDecode, UiText.English.Operations ).Accepted );
        time.Advance( Timing.RetryMilliseconds );
        EditingTestHost.Pump( );
        var notifications = 0;
        session.OperationChanged += ( ) => notifications++;

        time.Advance( 1 );
        EditingTestHost.Pump( );

        Assert.Equal( 0, notifications );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task BusyCodecDefersThenRetriesBackgroundAndObjectPixels( bool background )
    {
        var time = new ReadinessTestTime( );
        var codec = new PreviewImageCodec( );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", CanvasExportTests.Png( ) ) };
        using var session = new PreviewSession( time, shapeClipboard: clipboard, imageCodec: codec );
        session.Resize( new( 320, 240 ), 1 );
        session.Handle( new PointerMoved( session.Now, new( 160, 120 ), PointerButtons.None, Modifiers.None ) );
        session.Execute( background ? CommandNames.PasteImageScene : CommandNames.PasteShapes );
        await session.ImageWork;
        session.Execute( CommandNames.EnterPenMode );
        using var release = new ManualResetEventSlim( );
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var blocker = Task.Run( ( ) => codec.Run( CancellationToken.None, ( ) =>
        {
            entered.SetResult( );
            release.Wait( );

            return true;
        } ) );
        await entered.Task;
        try
        {
            session.Render( );
            await WaitForDecode( session );
            session.Render( );
            Assert.NotEqual( SKColors.Red, session.Target!.GetPixel( 160, 120 ) );
            Assert.True( time.ActiveTimers > 0 );
            time.Advance( Timing.BeforeRetryMilliseconds );
            EditingTestHost.Pump( );
            Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ObjectDecode ) );
            Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.BackgroundDecode ) );
        }
        finally
        {
            release.Set( );
            await blocker;
        }

        time.Advance( 1 );
        EditingTestHost.Pump( );
        await WaitForDecode( session );
        await ImageFeatureTests.WaitForPixels( session );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( 160, 120 ) );
        session.Dispose( );
        Assert.Equal( 0, time.ActiveTimers );
    }

    [AvaloniaFact]
    public async Task MissingAssetCanBeInstalledLaterWithoutChangingTheDocument( )
    {
        using var source = new PreviewSession( );
        source.Resize( new( 320, 240 ), 1 );
        ImageFeatureTests.ImportScene( source );
        using var session = new PreviewSession( );
        session.Restore( source.Snapshot );
        session.Resize( new( 320, 240 ), 1 );
        session.Render( );
        await WaitForDecode( session );
        session.Render( );
        Assert.NotEqual( SKColors.Red, session.Target!.GetPixel( 160, 120 ) );
        var document = session.Snapshot.Document;
        var asset = Assert.Single( source.ImageAssets );

        session.Apply( Outcome.With( new InstallImageAsset( asset.Key, asset.Value ) ) );
        await ImageFeatureTests.WaitForPixels( session );

        Assert.Same( document, session.Snapshot.Document );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( 160, 120 ) );
    }

    internal static async Task WaitForDecode( PreviewSession session )
    {
        for ( var attempt = 0; attempt < Timing.MaximumPolls; attempt++ )
        {
            var policy = session.Controller.State.Operations;
            if ( !policy.IsBusy( OperationSlot.ObjectDecode ) && !policy.IsBusy( OperationSlot.BackgroundDecode ) )
            {
                return;
            }

            await Task.Delay( Timing.PollMilliseconds, TestContext.Current.CancellationToken );
        }

        Assert.Fail( "The image decoder did not complete within its test budget." );
    }

    private static class Timing
    {
        internal const int BeforeRetryMilliseconds = 999;

        internal const int RetryMilliseconds = 1000;

        internal const int MaximumPolls = 400;

        internal const int PollMilliseconds = 10;
    }
}
