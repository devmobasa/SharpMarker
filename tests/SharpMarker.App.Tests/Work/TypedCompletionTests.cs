using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// Completions keep their declared payload type from the worker through the owner queue to the slot's handler. A payload of
/// another type is refused, logged and disposed once; a stale or late payload is still released and disposed once.
/// </summary>
public sealed class TypedCompletionTests
{
    public static TheoryData<OperationSlot> Slots { get; } = [.. Enum.GetValues<OperationSlot>( )];

    [Theory]
    [MemberData( nameof( Slots ) )]
    public async Task EverySlotsPayloadRoundTripsFromItsWorkerToItsHandler( OperationSlot slot )
    {
        var scenario = Scenario.Start( );
        var admission = scenario.App.State.Operations.Admit( slot, UiText.English.Operations, true );
        Assert.True( admission.Accepted );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var posted = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var workers = new OperationWorkers( result =>
        {
            queue.Post( result );
            posted.TrySetResult( );
        }, NullLogger.Instance );

        Worker( slot )( workers, admission.Id, scenario );
        await posted.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        OperationCompletion? delivered = null;
        queue.Drain( result =>
        {
            var service = Assert.IsType<ServiceCompleted>( result );
            workers.Complete( service.Operation );
            delivered = service.Take( );
            scenario.Complete( service.Operation, delivered );
        } );

        Assert.Equal( OperationSpecs.For( slot )
            .PayloadType, delivered!.PayloadType );

        Assert.Null( delivered.Failure );
        Assert.DoesNotContain( scenario.Effects, effect => effect is RefusedOperationResult );
        Assert.NotEqual( "Operation failed; the drawing was retained", scenario.App.State.Notices.Text );
        Assert.False( scenario.App.State.Operations.IsBusy( slot ) );
    }

    [Fact]
    public void AMismatchedPayloadIsRefusedLoggedAndDisposedOnceInsteadOfShownAsSuccess( )
    {
        using var host = Host.Start( );
        var live = host.Controller.State.Operations.Admit( OperationSlot.Review, UiText.English.Operations );
        var payload = new CountedPayload( );
        host.Handle( new ServiceCompleted( live.Id, OperationCompletion.Of( payload ) ) );

        Assert.Equal( 1, payload.Disposals );
        Assert.Equal( "Operation failed; the drawing was retained", host.Controller.State.Notices.Text );
        Assert.False( host.Controller.State.Operations.IsBusy( OperationSlot.Review ) );
        Assert.Contains( "returned CountedPayload, not ReviewImage; the result was refused", host.Log( ) );

        // A cancel request keeps the identity's slot while the worker stops, so its late payload is still judged.
        var canceling = host.Controller.State.Operations.Admit( OperationSlot.Review, UiText.English.Operations );
        host.Controller.State.Operations.RequestCancel( OperationSlot.Review );
        var stopped = new CountedPayload( );
        host.Handle( new ServiceCompleted( canceling.Id, OperationCompletion.Of( stopped ) ) );
        Assert.Equal( 1, stopped.Disposals );
        Assert.Equal( 2, Refusals( host.Log( ) ) );

        // A retired identity has no slot left to judge against; its payload is released.
        var retired = host.Controller.State.Operations.Admit( OperationSlot.Review, UiText.English.Operations );
        host.Controller.State.Operations.Cancel( OperationSlot.Review );
        var late = new CountedPayload( );
        host.Handle( new ServiceCompleted( retired.Id, OperationCompletion.Of( late ) ) );
        Assert.Equal( 1, late.Disposals );
        Assert.Equal( 2, Refusals( host.Log( ) ) );
    }

    private static int Refusals( string log ) => log.Split( "the result was refused" )
                                                     .Length -
                                                 1;

    [Fact]
    public void StaleAndLateResultsOfTheDeclaredTypeAreRejectedAndDisposedOnce( )
    {
        using var host = Host.Start( );
        var operations = host.Controller.State.Operations;
        var before = host.Controller.State.Session;
        var canceled = operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        operations.Cancel( OperationSlot.ShapeClipboard );
        var stale = new CountedShapes( );
        host.Handle( new ServiceCompleted( canceled.Id, OperationCompletion.Of<ShapeClipboardResult>( stale ) ) );

        var expired = operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        Assert.Contains( expired.Id, operations.Expire( long.MaxValue ) );
        var late = new CountedShapes( );
        host.Handle( new ServiceCompleted( expired.Id, OperationCompletion.Of<ShapeClipboardResult>( late ) ) );

        Assert.Equal( 1, stale.Disposals );
        Assert.Equal( 1, late.Disposals );
        Assert.Same( before, host.Controller.State.Session );
        Assert.DoesNotContain( "the result was refused", host.Log( ) );
    }

    /// <summary>A worker per slot that returns the payload type its table row declares.</summary>
    private static Action<OperationWorkers, OperationId, Scenario> Worker( OperationSlot slot ) => slot switch
    {
        OperationSlot.Review or OperationSlot.ReviewCut => Returns<ReviewImage>( _ =>
            new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 4, 3, new DiagnosticWorkerNotice( "Canvas" ) ) ),
        OperationSlot.Import => Returns<ImportedImage>( _ => new ImportedImage( Asset( ), new byte[] { 1 }, "Imported" ) ),
        OperationSlot.PdfImport => Returns<ImportedPdf>( _ => new ImportedPdf( "Imported", [], 0 ) ),
        OperationSlot.RecordingStart => Returns<RecordingBegun>( _ => new RecordingBegun( ) ),
        OperationSlot.ShapeClipboard => Returns<ShapeClipboardResult>( s => new CopiedShapes( s.Scene.Id, [], false, true ) ),
        OperationSlot.BackgroundDecode => Returns<BackgroundDecodeResult>( _ => new BackgroundDecoded( Asset( )
            .Id, null ) ),
        OperationSlot.ObjectDecode => Returns<ObjectPixelsReady>( _ => new ObjectPixelsReady( Asset( )
            .Id, null ) ),
        OperationSlot.ZoomFreeze or OperationSlot.RedactionFreeze => Returns<FrozenCaptured>( s => new FrozenCaptured( s.Scene.Id, new( Asset( )
            .Id, true ), new byte[] { 1 } ) ),
        OperationSlot.ColorSample => Returns<Rgba>( _ => new Rgba( 1, 2, 3 ) ),
        OperationSlot.ColorPaste => Returns<string>( _ => "#3584E4" ),
        OperationSlot.TextCopy => Returns<TextCopied>( _ => new TextCopied( Guid.NewGuid( ), 0, false, [(0, 1)] ) ),
        OperationSlot.TextPaste => Returns<TextPaste>( _ => new TextPaste( Guid.NewGuid( ), 0, "text" ) ),
        OperationSlot.SessionFile => Returns<SessionFileResolved>( _ => new SessionFileResolved( null, false, true, "Recent session removed" ) ),
        OperationSlot.TextRecognition => Returns<TextRecognized>( _ => new TextRecognized( 12, false ) ),
        _ => Returns<OperationMessage>( _ => new OperationMessage( "Done" ) )
    };

    private static Action<OperationWorkers, OperationId, Scenario> Returns<T>( Func<Scenario, OperationCompletion<T>> payload ) where T : notnull =>
        ( workers, id, scenario ) =>
        {
            var result = payload( scenario );
            workers.Start( id, _ => Task.FromResult( result ) );
        };

    private static AssetInfo Asset( ) => new( new( new string( 'a', 64 ) ), "image/png", 1, 1, 1 );

    private sealed class CountedPayload : IDisposable
    {
        internal int Disposals { get; private set; }

        public void Dispose( ) => Disposals++;
    }

    private sealed record CountedShapes : ShapeClipboardResult, IDisposable
    {
        internal int Disposals { get; private set; }

        public void Dispose( ) => Disposals++;
    }

    /// <summary>The daemon application without a display, as the restore notice tests build it, with a readable log file.</summary>
    private sealed class Host : IDisposable
    {
        private readonly DirectoryInfo _root;

        private readonly ActiveApplication _app;

        private readonly string _log;

        private readonly Action<OwnerResult> _handle;

        private Host( DirectoryInfo root )
        {
            _root = root;
            _log = Path.Combine( root.FullName, "app.log" );
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            _app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--log-file", _log] ), paths, store, store.Load( ) );

            Controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", flags )!.GetValue( _app )!;
            _handle = new Action<OwnerResult>( _app.Handle );
        }

        internal InteractionController Controller { get; }

        internal static Host Start( ) => new( Directory.CreateTempSubdirectory( "sm-typed-completion-" ) );

        internal void Handle( OwnerResult result ) => _handle( result );

        internal string Log( )
        {
            using var stream = new FileStream( _log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete );
            using var reader = new StreamReader( stream );

            return reader.ReadToEnd( );
        }

        public void Dispose( )
        {
            try
            {
                _app.Dispose( );
            }
            finally
            {
                _root.Delete( true );
            }
        }
    }
}
