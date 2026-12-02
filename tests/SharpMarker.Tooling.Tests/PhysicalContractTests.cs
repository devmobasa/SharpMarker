using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class PhysicalContractTests
{
    [Fact]
    public void BufferDimensionsComeFromTheLastAttachedBufferOfTheSelectedSurface( )
    {
        const string trace = """
                             wl_shm_pool#2.create_buffer(new id wl_buffer#3, 0, 3840, 2160, 15360, 0)
                             wl_shm_pool#2.create_buffer(new id wl_buffer#4, 0, 4608, 2592, 18432, 0)
                             wl_surface#8.attach(wl_buffer#4, 0, 0)
                             wl_surface#9.attach(wl_buffer#3, 0, 0)
                             """;

        Assert.Equal( (4608, 2592), PhysicalMeasurement.BufferSize( trace, 8 ) );
        Assert.Throws<InvalidDataException>( ( ) => PhysicalMeasurement.BufferSize( trace, 10 ) );
        var reused = trace + "\nwl_shm_pool#2.create_buffer(new id wl_buffer#4, 0, 3840, 2160, 15360, 0)\n" + "wl_surface#8.attach(wl_buffer#4, 0, 0)\n";
        Assert.Equal( (3840, 2160), PhysicalMeasurement.BufferSize( reused, 8 ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task PhysicalCliRequiresExplicitOptInBeforeCreatingArtifacts( )
    {
        using var work = new Workspace( );
        var output = Path.Combine( work.Root, "untouched" );
        var result = await ToolCliTests.Run( "measure", "physical", "--output", output );
        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "--prepare-only", result.Error );
        Assert.False( Directory.Exists( output ) );
    }

    [Fact]
    public async Task CursorRestoreRetriesFailureAndChecksTheActualGlobalPosition( )
    {
        var attempts = 0;
        var receipt = await CursorRestorer.Restore( new CursorTarget( "DP-3", 100, 100, 25, 30 ), -75, 30,
            ( _, _ ) => Task.FromResult( new CommandResult( ++attempts == 1 ? 1 : 0, "", "" ) ),
            ( _ ) => Task.FromResult( new JsonObject { ["x"] = attempts == 2 ? -80 : -75, ["y"] = 30 } ), TestContext.Current.CancellationToken );

        Assert.True( receipt["restored"]!.GetValue<bool>( ) );
        Assert.Equal( 3, receipt["attempts"]!.AsArray( )
            .Count );

        var failed = await CursorRestorer.Restore( new CursorTarget( "DP-3", 100, 100, 25, 30 ), -75, 30,
            ( _, _ ) => Task.FromResult( new CommandResult( 0, "", "" ) ), ( _ ) => Task.FromResult( new JsonObject { ["x"] = 0, ["y"] = 0 } ),
            TestContext.Current.CancellationToken );

        Assert.False( failed["restored"]!.GetValue<bool>( ) );
    }

    [Fact]
    public async Task AFailedCursorRestoreIsReportedTogetherWithTheRunFailureAndIsNeverRetried( )
    {
        var released = false;
        var original = new PointerBarrierTimeout( "Input barrier timed out." );

        Task Release( )
        {
            released = true;

            return Task.CompletedTask;
        }

        static Task FailedRestore( ) => throw new IOException( "Original cursor restoration was not confirmed." );

        var both = await Assert.ThrowsAsync<HarnessCleanupException>( ( ) => HarnessCleanup.Finish( original, Release, FailedRestore ) );

        Assert.True( released );
        Assert.Same( original, both.Original );
        Assert.Contains( "Input barrier timed out.", both.Message );
        Assert.Contains( "cursor restoration was not confirmed", both.Message );
        var attempts = 0;
        using var work = new Workspace( );
        await Assert.ThrowsAsync<HarnessCleanupException>( ( ) => MeasurementRetry.Run( Path.Combine( work.Root, "run" ), ( _, _ ) =>
        {
            attempts++;

            throw both;
        }, TestContext.Current.CancellationToken ) );

        Assert.Equal( 1, attempts );
    }

    [Fact]
    public async Task WithoutARunFailureTheCleanupFailureItselfIsThrownAfterEveryStepRuns( )
    {
        var restored = false;

        static Task FailedRelease( ) => throw new IOException( "Input release failed." );

        Task Restore( )
        {
            restored = true;

            return Task.CompletedTask;
        }

        var error = await Assert.ThrowsAsync<IOException>( ( ) => HarnessCleanup.Finish( null, FailedRelease, Restore ) );

        Assert.Equal( "Input release failed.", error.Message );
        Assert.True( restored );
        await HarnessCleanup.Finish( new IOException( "run" ), Restore );
    }

    [Fact]
    public async Task CursorRestoreBudgetFailureProducesAnHonestFailedReceipt( )
    {
        using var cancelled = new CancellationTokenSource( );
        cancelled.Cancel( );
        var receipt = await CursorRestorer.Restore( new CursorTarget( "DP-1", 100, 100, 10, 20 ), 10, 20,
            ( _, token ) => Task.FromCanceled<CommandResult>( token ), ( token ) => Task.FromCanceled<JsonObject>( token ), cancelled.Token );

        Assert.False( receipt["restored"]!.GetValue<bool>( ) );
        Assert.NotEmpty( receipt["attempts"]!.AsArray( ) );
    }

    [Fact]
    public void AMeasurementRunsEverySupportedGestureOrTheNonEmptySubsetItNames( )
    {
        static MeasurementRequest Request( IReadOnlyList<string>? gestures ) =>
            new( "app", "vptr", "probe", "dotnet", "out", "TEST",
                [], new Dictionary<string, string>( ), Gestures: gestures );

        Assert.Equal( ["toolbar", "width", "stroke", "spotlight", "zoom", "pan"], PhysicalMeasurement.Gestures( Request( null ) ) );
        Assert.Equal( ["pan", "zoom"], PhysicalMeasurement.Gestures( Request( ["pan", "zoom"] ) ) );
        Assert.Throws<ArgumentException>( ( ) => PhysicalMeasurement.Gestures( Request( [] ) ) );
        Assert.Throws<ArgumentException>( ( ) => PhysicalMeasurement.Gestures( Request( ["zoom", "spin"] ) ) );
    }
}
