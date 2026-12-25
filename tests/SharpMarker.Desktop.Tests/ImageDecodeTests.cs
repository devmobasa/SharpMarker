using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class ImageDecodeTests
{
    [AvaloniaFact]
    public async Task PracticeRefusesAPasteAndLeavingKeepsTheOriginalImage( )
    {
        var at = new Point2( 500, 450 );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        session.Resize( new( 1000, 700 ), 1 );
        await PasteAt( session, at );
        var original = session.Snapshot.Document;
        var originalImage = Assert.IsType<ImageShape>( Assert.Single( original.Active.Shapes ) );
        var originalBytes = session.ImageAssets[originalImage.Asset];

        session.Apply( session.Controller.BeginOnboardingShowing( ) );
        session.Execute( CommandNames.ReplayTour );
        clipboard.Data = new( "image/png", TestImages.Png( SKColors.Lime ) );

        await PasteAt( session, at );

        Assert.Contains( "Skip tour", session.Controller.State.Notices.Text );
        Assert.Empty( session.Controller.State.Scene.Shapes.OfType<ImageShape>( ) );
        Assert.Equal( originalImage.Asset, Assert.Single( session.ImageAssets ).Key );

        session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.Shift ) );
        session.Execute( CommandNames.EnterPenMode );

        session.Render( );
        await WaitForDecode( session );
        session.Render( );

        Assert.Null( session.Controller.DrawingBeforeTour );
        Assert.Same( original, session.Controller.State.Session.Document );
        Assert.Same( originalBytes, Assert.Single( session.ImageAssets ).Value );
        Assert.Equal( SKColors.Red, session.Target!.GetPixel( ( int ) at.X, ( int ) at.Y ) );
    }

    private static Task PasteAt( PreviewSession session, Point2 at )
    {
        session.Handle( new PointerMoved( session.Now, at, PointerButtons.None, Modifiers.None ) );
        session.Execute( CommandNames.PasteShapes );

        return session.ImageWork;
    }

    [AvaloniaFact]
    public async Task DueRetryWaitsForTheBusyObjectSlotWithoutPolling( )
    {
        var time = new ReadinessTestTime( );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        using var session = new PreviewSession( new PreviewSessionServices { Time = time, ShapeClipboard = clipboard } );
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
        var codec = new ImageDecodeSlot( );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        using var session = new PreviewSession( new PreviewSessionServices { Time = time, ShapeClipboard = clipboard, ImageCodec = codec } );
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
