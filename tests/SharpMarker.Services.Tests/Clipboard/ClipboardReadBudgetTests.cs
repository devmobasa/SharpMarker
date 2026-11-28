using System.Text;
using SharpMarker.Domain;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A clipboard read that hangs ends at its five-second budget on the clock the service was given, and not before; it used to wait on the
/// system clock. The helper answers every step at once except the one each test hangs, the type listing or the payload, so that step's
/// budget is the only thing that can end the wait. The test reads the token the helper waits on right after it moves the clock, which cancels in that call, so
/// the check does not wait on a continuation. The budget is written here as a literal, so a change to it fails.
/// </summary>
public sealed class ClipboardReadBudgetTests
{
    /// <summary>Long enough for an answer that is already due, far shorter than the budget on the system clock.</summary>
    private static readonly TimeSpan Answer = TimeSpan.FromSeconds( 1 );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ADetailedReadThatHangsEndsAtFiveSecondsOnTheGivenClock( bool listingHangs )
    {
        var runner = HangingAt( "image/png", listingHangs );
        var time = ManualClock( );
        var clipboard = new ClipboardService( time, runner );

        await AssertEndsAtFiveSeconds( time, runner, clipboard.ReadDetailedAsync( ["image/png"], TestContext.Current.CancellationToken ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ATextReadThatHangsEndsAtFiveSecondsOnTheGivenClock( bool listingHangs )
    {
        var runner = HangingAt( "text/plain", listingHangs );
        var time = ManualClock( );
        var clipboard = new ClipboardService( time, runner );

        await AssertEndsAtFiveSeconds( time, runner, clipboard.ReadTextAsync( TestContext.Current.CancellationToken ) );
    }

    /// <summary>
    /// A copy that could not publish leaves a fingerprint, so the next read compares it after its detailed read has ended: only the
    /// channel's own budget bounds that comparison.
    /// </summary>
    [Fact]
    public async Task AShapeReadWhoseFingerprintHangsEndsAtFiveSecondsOnTheClipboardsClock( )
    {
        var stop = TestContext.Current.CancellationToken;
        var runner = new ScriptedRunner( "text/x-other" );
        var time = ManualClock( );
        var channel = new ShapeClipboardChannel( new ClipboardService( time, runner ) );

        Assert.False( await channel.CopyAsync( Content( ), stop ) );

        runner.PayloadHangs = true;
        await AssertEndsAtFiveSeconds( time, runner, channel.ReadAsync( stop ) );
    }

    private static async Task AssertEndsAtFiveSeconds( ManualTimeProvider time, ScriptedRunner runner, Task read )
    {
        var stop = TestContext.Current.CancellationToken;
        await runner.Hanging.Task.WaitAsync( Answer, stop );

        time.Advance( TimeSpan.FromMilliseconds( 4999 ) );
        Assert.False( runner.Waiting.IsCancellationRequested );

        time.Advance( TimeSpan.FromMilliseconds( 1 ) );
        Assert.True( runner.Waiting.IsCancellationRequested );

        var ended = await Record.ExceptionAsync( ( ) => read.WaitAsync( Answer, stop ) );
        Assert.True( ended is null or OperationCanceledException, $"The read ended with {ended}" );
    }

    private static ManualTimeProvider ManualClock( ) => new( timers: ManualTimeProvider.TimerScheduling.Manual );

    /// <summary>A helper that hangs on listing the types, or lists them at once and hangs on the payload.</summary>
    private static ScriptedRunner HangingAt( string offered, bool listingHangs ) =>
        new( offered ) { ListingHangs = listingHangs, PayloadHangs = !listingHangs };

    private static ShapeClipboardContent Content( )
    {
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 40, 20 ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle )
        };

        return new( Guid.NewGuid( ), 1, [shape], [] );
    }

    /// <summary>
    /// A clipboard helper that fails every write, lists <c>offered</c> and reads a payload, each at once. A listing while
    /// <see cref="ListingHangs"/> is set, or a payload read while <see cref="PayloadHangs"/> is, waits instead until its token is
    /// cancelled, and keeps that token in <see cref="Waiting"/>.
    /// </summary>
    private sealed class ScriptedRunner( string offered ) : IProcessRunner
    {
        internal TaskCompletionSource Hanging { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal bool ListingHangs { get; init; }

        internal bool PayloadHangs { get; set; }

        internal CancellationToken Waiting { get; private set; }

        public async Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
            CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
            IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
        {
            // A write runs as setsid --wait wl-copy --type <mime>.
            if ( arguments.Contains( "wl-copy" ) )
            {
                return new( 1, [], "No clipboard to publish to" );
            }

            var listing = arguments.Contains( "--list-types" );
            if ( listing ? ListingHangs : PayloadHangs )
            {
                Waiting = cancellationToken;
                Hanging.TrySetResult( );

                return await HangAsync( cancellationToken );
            }

            if ( listing )
            {
                return new( 0, Encoding.UTF8.GetBytes( offered ), string.Empty );
            }

            return new( 0, "payload"u8.ToArray( ), string.Empty );
        }

        private static async Task<ProcessResult> HangAsync( CancellationToken cancellationToken )
        {
            try
            {
                await Task.Delay( Timeout.InfiniteTimeSpan, cancellationToken );
            }
            catch ( OperationCanceledException )
            {
                // The budget ended the wait, as a cancelled helper reports it below.
            }

            return new( -1, [], "Canceled", ProcessFailure.Canceled );
        }
    }
}
