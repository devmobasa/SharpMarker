using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DecisionObservationTests
{
    private const int HistorySteps = 4096;

    private const int Settles = 128;

    private const long MaximumSettleBytes = 1024;

    private const int CollectionAttempts = 3;

    [Fact]
    public void ADeferredMissingImageDoesNotWalkHistoryDuringAnEdit( )
    {
        var session = Session.Create( );
        var page = session.Document.Active;
        var step = new HistoryStep( "Draw", page, page );
        var history = new SceneHistory( [.. Enumerable.Repeat( step, HistorySteps )], [] );
        session = session with { Histories = session.Histories.SetItem( page.Id, history ) };
        var runtime = Runtime( session );
        runtime.Decisions.MissingImagesFound( [new( new string( 'a', 64 ) )] );
        runtime.Decisions.Later( runtime.Decisions.Current! );
        var changed = session with { Document = session.Document with { Scenes = [page with { Name = "Edited" }] } };
        Assert.True( runtime.Publisher.Publish( changed ) );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        runtime.Decisions.Synchronize( );
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        TestContext.Current.TestOutputHelper?.WriteLine( $"Missing-image settle: {bytes} bytes; retained steps: {HistorySteps}." );

        Assert.True( bytes < MaximumSettleBytes, $"A settled edit allocated {bytes} bytes while {HistorySteps} steps were retained." );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void EndedObservationsDoNotRootThePreviousDocumentOrHistory( bool shapeObservation )
    {
        var (runtime, document, histories) = ReplacedSnapshot( shapeObservation );
        for ( var attempt = 0; attempt < CollectionAttempts; attempt++ )
        {
            GC.Collect( );
            GC.WaitForPendingFinalizers( );
        }

        Assert.False( document.TryGetTarget( out _ ) );
        Assert.False( histories.TryGetTarget( out _ ) );
        GC.KeepAlive( runtime );
    }

    [Fact]
    public void AResolvedOwnerPredicateIsNeverEvaluatedAgain( )
    {
        var runtime = Runtime( Session.Create( ) );
        var current = true;
        var reads = 0;
        runtime.Decisions.ConditionFound( new( DecisionKind.Configuration, "config",
            new ConfigurationFileNotice( "config.json", SettingsError.Io, true ), DecisionResolution.Settings ), ( ) =>
        {
            reads++;

            return current;
        } );
        runtime.Decisions.Synchronize( );
        current = false;
        runtime.Decisions.Synchronize( );
        var retiredReads = reads;
        runtime.Decisions.Synchronize( );
        runtime.Decisions.Synchronize( );

        Assert.Equal( retiredReads, reads );
    }

    [Fact]
    public void RetiredRestoredDrawingsLeaveNoPerSettleRemovalAllocation( )
    {
        var drawn = DrawnSession( );
        var runtime = Runtime( drawn );
        runtime.Decisions.AnnounceDrawings( );
        Assert.True( runtime.Publisher.Publish( Session.Create( ) ) );
        runtime.Decisions.Synchronize( );
        runtime.Decisions.Synchronize( );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Settles; index++ )
        {
            runtime.Decisions.Synchronize( );
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        TestContext.Current.TestOutputHelper?.WriteLine( $"Retired drawings: {bytes} bytes across {Settles} settles." );
        Assert.True( bytes < MaximumSettleBytes, $"Retired drawings allocated {bytes} bytes across {Settles} settles." );
    }

    [Fact]
    public void RemovingOneExcessShapeUpdatesTheFactsWithoutEndingLater( )
    {
        var config = DeferredConfig( ) with { Session = new( ) { MaxShapesPerPage = 1 } };
        var s = Scenario.StartCanvas( config, session: DrawnSession( ) );
        s.App.ObserveSessionLimits( );
        DocumentDecisionTests.Click( s, "Later" );
        s.App.State.Selection = [s.Scene.Shapes[0].Id];
        s.App.State.Primary = s.Scene.Shapes[0].Id;
        s.Command( CommandNames.DeleteSelected );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.DoesNotContain( "recoveries", s.Surfaces );
        s.Command( CommandNames.ShowWaitingMessages );
        Assert.Contains( "2 shapes, above the limit of 1", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Fact]
    public void ProgressKeepsTheSameOverfullPageWhenAnotherPageNowHasAsManyShapes( )
    {
        var original = DrawnSession( );
        var first = original.Document.Active;
        var shapes = ShapesWithNewIds( first.Shapes );
        var other = Scene.Create( "Other" ) with { Shapes = [.. shapes, first.Shapes[0] with { Id = ShapeId.New( ) }] };
        var document = original.Document with { Scenes = [first, other] };
        var session = original with
        {
            Document = document.Activate( other.Id ),
            Histories = original.Histories.Add( other.Id, SceneHistory.Empty )
        };
        var config = DeferredConfig( ) with { Session = new( ) { MaxShapesPerPage = 1 } };
        var s = Scenario.StartCanvas( config, session: session );
        s.App.ObserveSessionLimits( );
        Assert.Contains( "Other", s.DisplayText( ), StringComparison.Ordinal );
        DocumentDecisionTests.Click( s, "Later" );
        s.App.State.Selection = [other.Shapes[0].Id];
        s.App.State.Primary = other.Shapes[0].Id;
        s.Command( CommandNames.DeleteSelected );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        s.Command( CommandNames.ShowWaitingMessages );
        Assert.Contains( "Other", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( "3 shapes, above the limit of 1", s.DisplayText( ), StringComparison.Ordinal );
        DocumentDecisionTests.Click( s, "Later" );
        for ( var index = 0; index < 2; index++ )
        {
            s.App.State.Selection = [s.Scene.Shapes[0].Id];
            s.App.State.Primary = s.Scene.Shapes[0].Id;
            s.Command( CommandNames.DeleteSelected );
        }

        Assert.Contains( "recoveries", s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual visual && visual.Label == first.Name );
        Assert.Contains( "This page has 3 shapes", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Equal( other.Id, s.Scene.Id );
    }

    private static ImmutableArray<Shape> ShapesWithNewIds( ImmutableArray<Shape> shapes ) => shapes
        .Select( shape => shape with { Id = ShapeId.New( ) } )
        .ToImmutableArray( );

    [Fact]
    public void LoadingOneMissingImageUpdatesTheFactsWithoutEndingLater( )
    {
        var s = Scenario.Start( DeferredConfig( ) );
        AssetId first = new( new string( 'a', 64 ) );
        AssetId second = new( new string( 'b', 64 ) );
        s.App.MissingImagesFound( [first, second] );
        DocumentDecisionTests.Click( s, "Later" );
        s.App.ImageRestored( first );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        s.Command( CommandNames.ShowWaitingMessages );
        Assert.Contains( "1 session images missing", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Fact]
    public void StorageProgressUpdatesTheFactsWithoutEndingLater( )
    {
        var s = Scenario.Start( DeferredConfig( ) );
        ShowStorage( s, 700 );
        DocumentDecisionTests.Click( s, "Later" );
        ShowStorage( s, 600 );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        s.Command( CommandNames.ShowWaitingMessages );
        Assert.Contains( "600 MiB", s.DisplayText( ), StringComparison.Ordinal );
    }

    private static void ShowStorage( Scenario s, long size )
    {
        var notice = new StorageDecisionNotice( size, 512, "Drawing.wayscriber" );
        s.App.ShowDecision( new( DecisionKind.SessionStorage, notice.ToString( ), notice, DecisionResolution.Sessions ) );
    }

    private static AppConfig DeferredConfig( ) => new( ) { Overlay = new( ) { DecisionLater = DecisionLater.UntilChanged } };

    private static InteractionRuntime Runtime( Session session ) => new( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ), session );

    private static Session DrawnSession( )
    {
        var s = Scenario.StartCanvas( );
        for ( var index = 0; index < 3; index++ )
        {
            s
                .Press( 300, 100 + index * 30 )
                .Move( 350, 120 + index * 30 )
                .Release( );
        }

        return s.Session;
    }

    [MethodImpl( MethodImplOptions.NoInlining )]
    private static (InteractionRuntime Runtime, WeakReference<Document> Document,
        WeakReference<ImmutableDictionary<SceneId, SceneHistory>> Histories) ReplacedSnapshot( bool shapeObservation )
    {
        var original = Session.Create( );
        var runtime = Runtime( original );
        if ( shapeObservation )
        {
            runtime.Decisions.ObserveSessionLimits( start: true );
        }
        else
        {
            runtime.Decisions.MissingImagesFound( [new( new string( 'a', 64 ) )] );
            runtime.Decisions.MissingImagesFound( [] );
        }

        var page = original.Document.Active with { Name = "Replacement" };
        var replacement = original with
        {
            Document = original.Document with { Scenes = [page] },
            Histories = ImmutableDictionary<SceneId, SceneHistory>.Empty.Add( page.Id, SceneHistory.Empty )
        };
        Assert.True( runtime.Publisher.Publish( replacement ) );

        return (runtime, new( original.Document ), new( original.Histories ));
    }
}
