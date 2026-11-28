using System.Buffers;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

[Collection( HotPathMeasurement.CollectionName )]
public sealed class SceneDiffMeasurements( ITestOutputHelper output )
{
    private const long ApplyBudgetBytes = 600_000;

    private const long AppendBudgetBytes = 450_000;

    private const int ShapeCount = 10_000;

    private const int ScratchCopiesPerBucket = 100;

    private const int MinimumScratchLength = 16;

    private const int MaximumScratchLength = 16_384;

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void SessionSaveCapturesAnAppendedStrokesHistory( )
    {
        var before = Scene( );
        var after = before with { Shapes = before.Shapes.Add( StrokeMeasurementFixture.LongStroke( ) ) };
        Action capture = ( ) => Assert.Single( SceneDiff.Between( before, after, Kinds ).Added );

        output.WriteLine( HotPathMeasurement.Measure( "session-save history capture", capture ) );
    }

    [Fact]
    public void AppendingOnADensePageHasABoundedDiffAllocation( )
    {
        var before = Scene( );
        var after = before with { Shapes = before.Shapes.Add( StrokeMeasurementFixture.LongStroke( ) ) };
        SceneDiff? diff = null;
        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => diff = SceneDiff.Between( before, after, Kinds ) );

        Assert.Single( diff!.Added );
        Assert.True( bytes <= AppendBudgetBytes, $"Append diff allocated {bytes} bytes." );
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void SessionRestoreReplaysAReplacementOnADensePage( )
    {
        var before = Scene( );
        var after = before with { Shapes = before.Shapes.SetItem( 0, before.Shapes[0] with { Locked = true } ) };
        var diff = SceneDiff.Between( before, after, Kinds );
        output.WriteLine( HotPathMeasurement.Measure( "session-restore history replay", ( ) => Assert.True( diff.Apply( before, Kinds ).Success ) ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ApplyingOnADensePageHasABoundedAllocation( bool scratchBuffersBusy )
    {
        var before = Scene( );
        var after = before with { Shapes = before.Shapes.SetItem( 0, before.Shapes[0] with { Locked = true } ) };
        var diff = SceneDiff.Between( before, after, Kinds );
        EditResult<Scene>? result = null;
        Action apply = ( ) => result = diff.Apply( before, Kinds );
        apply( );
        var held = RentScratchBuffers( scratchBuffersBusy );
        long bytes;
        try
        {
            var allocated = GC.GetAllocatedBytesForCurrentThread( );
            apply( );
            bytes = GC.GetAllocatedBytesForCurrentThread( ) - allocated;
        }
        finally
        {
            foreach ( var buffer in held )
            {
                ArrayPool<Shape>.Shared.Return( buffer, clearArray: true );
            }
        }

        Assert.True( result!.Success );
        Assert.True( result.Value.Shapes[0].Locked );
        output.WriteLine( $"Applying diff allocated {bytes} bytes; scratch buffers busy: {scratchBuffersBusy}." );
        Assert.True( bytes <= ApplyBudgetBytes, $"Applying diff allocated {bytes} bytes." );
    }

    private static List<Shape[]> RentScratchBuffers( bool busy )
    {
        var buffers = new List<Shape[]>( );
        if ( !busy )
        {
            return buffers;
        }

        // Other work can rent or trim LINQ's scratch arrays between warmup and replay.
        for ( var length = MinimumScratchLength; length <= MaximumScratchLength; length *= 2 )
        {
            for ( var copy = 0; copy < ScratchCopiesPerBucket; copy++ )
            {
                buffers.Add( ArrayPool<Shape>.Shared.Rent( length ) );
            }
        }

        return buffers;
    }

    private static Scene Scene( )
    {
        var prototype = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle ),
            Size = new( 10, 20 )
        };

        return Domain.Scene.Create( "dense" ) with
        {
            Shapes = [.. Enumerable.Range( 0, ShapeCount ).Select( _ => ( Shape ) (prototype with { Id = ShapeId.New( ) }) )]
        };
    }
}
