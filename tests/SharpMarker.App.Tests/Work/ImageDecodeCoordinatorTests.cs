using System.Collections.Immutable;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.App.Tests;

/// <summary>
/// The decode coordinator admits background and object decodes through the operation policy. A new background replaces the
/// running decode; object decodes run one at a time; each result is judged by its own operation, and each kind keeps its retry.
/// </summary>
public sealed class ImageDecodeCoordinatorTests
{
    [Fact]
    public void ANewBackgroundReplacesTheRunningDecodeAndOnlyItsImageIsInstalled( )
    {
        using var host = Host.Start( );
        var first = host.ImportScene( SKColors.Blue );
        host.Decodes.ScheduleBackground( );
        var replaced = Assert.Single( host.Requests<DecodeBackgroundImage>( ) ).Operation;

        // The first worker may finish before the replacement; its result waits in the owner queue either way.
        var second = host.ImportScene( SKColors.Red );
        host.Decodes.ScheduleBackground( );
        var current = host
            .Requests<DecodeBackgroundImage>( )[^1];

        Assert.Equal( second, current.Asset );
        Assert.Contains( host.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == replaced );
        host.DrainWhileBusy( OperationSlot.BackgroundDecode );

        // The replaced result, decoded or canceled, is stale: it neither installs its image nor ends the new decode's wait.
        Assert.NotEqual( first, second );
        Assert.Equal( second, Assert.Single( host.Refreshed ) );
        Assert.Equal( SKColors.Red, Color( host.Decodes.ReadPixels( second ) ) );
        Assert.False( host.Decodes.IsPending( second ) );
    }

    /// <summary>Another monitor's frozen tile is read as often as its composer asks, never pending, until the freeze ends.</summary>
    [Fact]
    public void AFrozenTileIsReadUntilTheFreezeEndsAndIsNeverPending( )
    {
        using var host = Host.Start( );
        var tile = new FrozenTilePixels( new( new string( 'c', 64 ) ), new RasterPixels( 1, 1, new byte[] { 0, 0, 255, 255 } ) );

        host.Decodes.InstallFrozenTiles( [tile] );
        host.Decodes.PixelsConsumed( tile.Asset );

        Assert.Equal( tile.Pixels, host.Decodes.ReadPixels( tile.Asset ) );
        Assert.False( host.Decodes.IsPending( tile.Asset ) );
        Assert.Equal( tile.Asset, Assert.Single( host.Refreshed ) );

        host.Decodes.ClearFrozenTiles( );
        Assert.Null( host.Decodes.ReadPixels( tile.Asset ) );
    }

    [Fact]
    public void ObjectDecodesRunOneAtATimeAndAStaleResultCannotEndTheFlight( )
    {
        using var host = Host.Start( );
        var assets = host.PasteImages( SKColors.Blue, SKColors.Red );
        host.Decodes.ScheduleObjects( );
        var flight = Assert.Single( host.Requests<DecodeObjectImage>( ) );

        host.Decodes.ScheduleObjects( );
        var other = host.Controller.State.Operations.Admit( OperationSlot.ColorCopy, UiText.English.Operations ).Id;

        host.Decodes.ObjectCompleted( other, OperationCompletion<ObjectPixelsReady>.Failed( "Operation timed out" ) );
        host.Decodes.ScheduleObjects( );

        Assert.Single( host.Requests<DecodeObjectImage>( ) );
        Assert.Null( host.Decodes.RetryAt );
        host.DrainWhileBusy( OperationSlot.ObjectDecode );
        host.Decodes.ScheduleObjects( );
        var next = host
            .Requests<DecodeObjectImage>( )[^1];

        Assert.NotEqual( flight.Asset, next.Asset );
        host.DrainWhileBusy( OperationSlot.ObjectDecode );

        Assert.Equal( SKColors.Blue, Color( host.Decodes.ReadPixels( assets[0] ) ) );
        Assert.Equal( SKColors.Red, Color( host.Decodes.ReadPixels( assets[1] ) ) );
        Assert.Equal( 2, host.Requests<DecodeObjectImage>( )
            .Count );
    }

    [Theory]
    [InlineData( false, 5 )]
    [InlineData( true, 1 )]
    public void AFailedObjectDecodeRetriesAfterFiveSecondsAndADeferredOneAfterOne( bool deferred, int seconds )
    {
        using var host = Host.Start( );
        var asset = host
            .PasteImages( SKColors.Blue )[0];

        host.Decodes.ScheduleObjects( );
        var flight = Assert.Single( host.Requests<DecodeObjectImage>( ) );
        var before = TimeProvider.System.GetTimestamp( );

        host.Deliver( flight.Operation,
            deferred ? new ObjectPixelsReady( asset, null, Deferred: true ) : OperationCompletion<ObjectPixelsReady>.Failed( "Operation timed out" ) );

        var after = TimeProvider.System.GetTimestamp( );
        var frequency = TimeProvider.System.TimestampFrequency;
        Assert.InRange( host.Decodes.RetryAt!.Value, before + seconds * frequency, after + seconds * frequency );
        Assert.True( host.Decodes.IsPending( asset ), "A retried object image is pending, not missing" );
        host.Decodes.ScheduleObjects( );
        Assert.Single( host.Requests<DecodeObjectImage>( ) );
    }

    private static SKColor Color( RasterPixels? pixels )
    {
        var bgra = Assert.IsType<RasterPixels>( pixels ).Bgra.Span;

        return new SKColor( bgra[2], bgra[1], bgra[0], bgra[3] );
    }

    /// <summary>The coordinator with the owner queue, workers, persistence and effect routing the application gives it.</summary>
    /// <summary>A deferred background's retry is retired once that background is no longer wanted, so its deadline cannot keep waking the owner.</summary>
    [Fact]
    public void ARetryForABackgroundNoLongerWantedIsRetired( )
    {
        using var host = Host.Start( );
        var asset = host.ImportScene( SKColors.Blue );
        host.Decodes.ScheduleBackground( );
        var request = Assert.Single( host.Requests<DecodeBackgroundImage>( ) );
        var deferred = OperationCompletion.Of<BackgroundDecodeResult>( new BackgroundDecodeDeferred( asset ) );
        host.Decodes.BackgroundCompleted( request.Operation, deferred );
        Assert.NotNull( host.Decodes.RetryAt );

        host.Controller.Execute( CommandNames.NewScene );
        host.Decodes.ScheduleBackground( );

        Assert.Null( host.Decodes.RetryAt );
    }

    /// <summary>A replay shows an image the scene no longer has: its frame's images are the ones decoded, so it shows rather than waits forever.</summary>
    [Fact]
    public void AReplaysFrameDecodesAnImageTheSceneNoLongerHas( )
    {
        var time = new ManualTimeProvider( );
        using var host = Host.Start( new AppConfig { Drawing = new( ) { ReplayStepMs = 100 } }, time );
        var asset = Assert.Single( host.PasteImages( SKColors.Blue ) );
        host.Decodes.ScheduleObjects( );
        host.DrainWhileBusy( OperationSlot.ObjectDecode );
        host.Decodes.PixelsConsumed( asset );
        host.Controller.Execute( CommandNames.EnterSelectMode );
        host.Controller.Execute( CommandNames.SelectAllObjects );
        host.Controller.Execute( CommandNames.DeleteSelected );
        Assert.Empty( host.Controller.State.Scene.Shapes );
        host.Decodes.ScheduleObjects( );
        var before = host.Requests<DecodeObjectImage>( ).Count;

        host.Controller.Execute( CommandNames.ReplayDrawing );
        time.Advance( TimeSpan.FromMilliseconds( 150 ) );
        host.Controller.Handle( new Tick( time.GetTimestamp( ) ) );
        host.Decodes.ScheduleObjects( );

        Assert.Equal( asset, Assert.IsType<ImageShape>( Assert.Single( host.Controller.State.ShownScene.Shapes ) ).Asset );
        Assert.True( host.Decodes.IsPending( asset ) );
        Assert.Equal( before + 1, host.Requests<DecodeObjectImage>( )
            .Count );

        host.DrainWhileBusy( OperationSlot.ObjectDecode );
        Assert.Equal( SKColors.Blue, Color( host.Decodes.ReadPixels( asset ) ) );
    }

    /// <summary>
    /// What is shown changes with every commit, undo and replay frame. Following its images asks only the shapes that hold one, and keeps
    /// what it follows while the images stay the same, so a page of strokes costs nothing for each of them.
    /// </summary>
    [Fact]
    public void FollowingTheShownImagesAllocatesNothingForShapesWithoutOne( )
    {
        using var host = Host.Start( );
        host.PasteImages( SKColors.Blue );
        host.PasteStrokes( ManyStrokes );
        host.PasteStrokes( 1 );
        host.Decodes.ScheduleObjects( );
        host.DrainWhileBusy( OperationSlot.ObjectDecode );

        var bytes = 0L;
        for ( var index = 0; index < ShownChanges; index++ )
        {
            host.Controller.Execute( index % 2 == 0 ? CommandNames.Undo : CommandNames.Redo );
            var before = GC.GetAllocatedBytesForCurrentThread( );
            host.Decodes.ScheduleObjects( );
            bytes += GC.GetAllocatedBytesForCurrentThread( ) - before;
        }

        Assert.True( bytes < FollowingBudgetBytes, $"Following the images of {ShownChanges} shown scenes allocated {bytes} bytes." );
    }

    private const int ManyStrokes = 2000;

    private const int ShownChanges = 20;

    /// <summary>Twenty scenes of 2,001 strokes and an image: well under one small object for each stroke of one scene.</summary>
    private const long FollowingBudgetBytes = 1024;

    private sealed class Host : IDisposable
    {
        private readonly DirectoryInfo _root;

        private readonly SkiaTextLayoutEngine _text = new( );

        private readonly OwnerCompletionQueue<OwnerResult> _queue = new( result => result.Dispose( ) );

        private readonly OperationWorkers _workers;

        private readonly SessionPersistence _persistence;

        private readonly TimeProvider _time;

        private Host( DirectoryInfo root, AppConfig? config, TimeProvider? time )
        {
            _root = root;
            _time = time ?? TimeProvider.System;
            _workers = new( result => _queue.Post( result ), NullLogger.Instance );
            Controller = new( config ?? new AppConfig( ), _time, _text, new( 320, 200 ) );
            _persistence = new( Path.Combine( root.FullName, "decode.wayscriber" ), _time, result => _queue.Post( result ) );
            _persistence.Start( Controller.State.Session );
            Decodes = new( Controller, session => new( _persistence.RetainSnapshot( session ), _persistence.PendingAssets ), _workers,
                new ImageDecodeSlot( ), Dispatch, ( ) => true, Refreshed.Add, _time );
        }

        internal InteractionController Controller { get; }

        internal ImageDecodeCoordinator Decodes { get; }

        internal List<Effect> Effects { get; } = [];

        internal List<AssetId?> Refreshed { get; } = [];

        internal static Host Start( AppConfig? config = null, TimeProvider? time = null ) =>
            new( Directory.CreateTempSubdirectory( "sm-decode-coordinator-" ), config, time );

        internal List<T> Requests<T>( ) where T : Effect => [.. Effects.OfType<T>( )];

        internal AssetId ImportScene( SKColor color )
        {
            var (asset, png) = Image( color );
            var import = Assert.Single( Controller
                .Execute( CommandNames.ImportImageScene )
                .Effects.OfType<OpenFileDialog>( ) );

            Complete( import.Operation, OperationCompletion.Of( new ImportedImage( asset, png, "Background" ) ) );

            return asset.Id;
        }

        internal AssetId[] PasteImages( params SKColor[] colors )
        {
            var images = colors
                .Select( Image )
                .ToArray( );

            var style = ToolSettings
                .Create( )
                .StyleFor( Tool.Image );

            var shapes = images
                .Select( ( image, index ) => ( Shape ) new ImageShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 10 + index * 40, 20 ), 0 ),
                    Size = new( 32, 16 ),
                    Asset = image.Asset.Id,
                    Style = style
                } )
                .ToImmutableArray( );

            var paste = Assert.Single( Controller
                .Execute( CommandNames.PasteShapes )
                .Effects.OfType<ReadPaste>( ) );

            Complete( paste.Operation,
                OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( Controller.State.Scene.Id, shapes,
                    [.. images.Select( image => new PasteAsset( image.Asset, image.Png ) )], "decode-test" ) ) );

            return [.. images.Select( image => image.Asset.Id )];
        }

        /// <summary>Pastes strokes of a few points each in one step.</summary>
        internal void PasteStrokes( int count )
        {
            var style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen );

            var strokes = Enumerable
                .Range( 0, count )
                .Select( index => ( Shape ) new StrokeShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( index % 40 * 5, index / 40 * 3 ), 0 ),
                    Style = style,
                    Points = [new( 0, 0 ), new( 3, 2 ), new( 6, 1 ), new( 9, 4 )]
                } )
                .ToImmutableArray( );

            var paste = Assert.Single( Controller
                .Execute( CommandNames.PasteShapes )
                .Effects.OfType<ReadPaste>( ) );

            Complete( paste.Operation,
                OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( Controller.State.Scene.Id, strokes, [], "decode-test" ) ) );
        }

        /// <summary>Delivers a completion as the owner loop delivers a worker's result.</summary>
        internal void Deliver( OperationId operation, OperationCompletion completion )
        {
            Decodes.ObjectCompleted( operation, completion );
            Decodes.BackgroundCompleted( operation, completion );
            Complete( operation, completion );
        }

        /// <summary>Runs queued completions as the owner loop does until no decode of the slot is running.</summary>
        internal void DrainWhileBusy( OperationSlot slot )
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 10 ) );
            while ( Controller.State.Operations.IsBusy( slot ) )
            {
                _queue.Drain( Handle );
                deadline.Token.ThrowIfCancellationRequested( );
                Thread.Sleep( 10 );
            }
        }

        private void Handle( OwnerResult result )
        {
            using ( result )
            {
                var service = Assert.IsType<ServiceCompleted>( result );
                _workers.Complete( service.Operation );
                Deliver( service.Operation, service.Take( ) );
            }
        }

        private void Complete( OperationId operation, OperationCompletion completion )
        {
            foreach ( var effect in Controller.Handle( new Completed( _time.GetTimestamp( ), operation, completion ) )
                         .Effects )
            {
                Dispatch( effect );
            }
        }

        private void Dispatch( Effect effect )
        {
            Effects.Add( effect );
            switch ( effect )
            {
                case CancelOperation cancel:
                    _workers.Cancel( cancel.Operation );

                    break;
                case DecodeBackgroundImage request:
                    Decodes.StartBackground( request, null );

                    break;
                case DecodeObjectImage request:
                    Decodes.StartObject( request );

                    break;
                case InstallBackgroundPixels pixels:
                    Decodes.InstallBackground( pixels );

                    break;
                case InstallObjectPixels pixels:
                    Decodes.InstallObject( pixels );

                    break;
                case InstallImageAsset image:
                    _persistence.InstallAsset( image.Asset, image.Png );
                    Decodes.AssetInstalled( image.Asset );

                    break;
                case ReleaseOperationResult release:
                    release.Result.Dispose( );

                    break;
            }
        }

        private static (AssetInfo Asset, ReadOnlyMemory<byte> Png) Image( SKColor color )
        {
            var png = ScenePngBuilder.Image( 32, 16, PngColor.Rgba, ( _, _ ) => color );
            var admitted = ImageImporter.Admit( png, TestContext.Current.CancellationToken );

            return (admitted.Asset!, png);
        }

        public void Dispose( )
        {
            try
            {
                _workers.Dispose( );
                _persistence.Dispose( );
                _queue.Dispose( );
                _text.Dispose( );
            }
            finally
            {
                _root.Delete( true );
            }
        }
    }
}
