using System.Globalization;
using System.Runtime.Versioning;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class ReplacingDesktopNotificationTests
{
    private const double HelperTimeoutSeconds = 30;

    [Theory]
    [InlineData( "--print-id", 0 )]
    [InlineData( "--replace-id", 0 )]
    [InlineData( "--print-id", 1.5 )]
    [Trait( "Category", "Linux" )]
    public async Task AnUnsupportedReplacementOptionFallsBackAndIsNotRetried( string option, double rejectionDelaySeconds )
    {
        var delay = rejectionDelaySeconds.ToString( CultureInfo.InvariantCulture );

        using var helper = new StandInTool( "sleep " + delay + "\nprintf '%s\\n' \"$*\" >> \"$0.calls\"\n" +
            "case \"$*\" in\n*" + option + "*) printf 'Unknown option " + option + "\\n' >&2; exit 1;;\nesac\n" +
            "printf '%s\\n' \"$*\" >> \"$0.shown\"\n" );

        var notification = new ReplacingDesktopNotification( helper.Path, HelperTimeoutSeconds );
        await notification.ShowAsync( "Show overlay", "First refusal", TestContext.Current.CancellationToken );
        await notification.ShowAsync( "Show overlay", "Second refusal", TestContext.Current.CancellationToken );

        var shown = File.ReadAllLines( helper.Path + ".shown" );
        Assert.Equal( 2, shown.Length );
        Assert.Contains( "First refusal", shown[0], StringComparison.Ordinal );
        Assert.Contains( "Second refusal", shown[1], StringComparison.Ordinal );
        var calls = File.ReadAllLines( helper.Path + ".calls" );
        Assert.Equal( 3, calls.Length );
        Assert.All( calls.Skip( 1 ), call => Assert.DoesNotContain( "--print-id", call, StringComparison.Ordinal ) );
        Assert.All( calls.Skip( 1 ), call => Assert.DoesNotContain( "--replace-id", call, StringComparison.Ordinal ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ABurstWaitsForEachReturnedIdBeforeReplacingTheSameNotification( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" +
            "case \"$*\" in\n*--replace-id=0*) sleep .05; printf '73\\n';;\n" +
            "*--replace-id=73*) printf '74\\n';;\n*) printf '75\\n';;\nesac\n" );

        var notification = new ReplacingDesktopNotification( helper.Path, HelperTimeoutSeconds );
        var sends = Enumerable.Range( 0, 8 ).Select( _ => notification.ShowAsync( "Show overlay", "Screenshot <&>",
            TestContext.Current.CancellationToken ) );

        // Each send is bounded by the helper budget, so the burst needs no shorter outer limit that load could exceed.
        await Task.WhenAll( sends );

        var calls = File.ReadAllLines( helper.Path + ".calls" );
        Assert.Equal( 8, calls.Length );
        Assert.Contains( "--replace-id=0", calls[0], StringComparison.Ordinal );
        Assert.Contains( "--replace-id=73", calls[1], StringComparison.Ordinal );
        Assert.Contains( "--replace-id=74", calls[2], StringComparison.Ordinal );
        Assert.All( calls.Skip( 3 ), call => Assert.Contains( "--replace-id=75", call, StringComparison.Ordinal ) );
        Assert.All( calls, call => Assert.Contains( "--print-id", call, StringComparison.Ordinal ) );
        Assert.All( calls, call => Assert.Contains( "Screenshot &lt;&amp;&gt;", call, StringComparison.Ordinal ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AFailedSendRetainsTheLastIdentityForTheNextUpdate( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" +
            "if [ ! -e \"$0.sent\" ]; then touch \"$0.sent\"; printf '73\\n'; else printf 'invalid id\\n'; exit 1; fi\n" );

        var notification = new ReplacingDesktopNotification( helper.Path, HelperTimeoutSeconds );
        await notification.ShowAsync( "Show overlay", "Screenshot", TestContext.Current.CancellationToken );
        await notification.ShowAsync( "Show overlay", "Image import", TestContext.Current.CancellationToken );
        await notification.ShowAsync( "Show overlay", "Settings", TestContext.Current.CancellationToken );

        var calls = File.ReadAllLines( helper.Path + ".calls" );
        Assert.Equal( 3, calls.Length );
        Assert.All( calls.Skip( 1 ), call => Assert.Contains( "--replace-id=73", call, StringComparison.Ordinal ) );
    }

    /// <summary>
    /// A send that fails, here through its completion callback, fails alone: the sends after it still reach the helper, and none of them
    /// fails with the earlier send's exception.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ASendThatFailsDoesNotStopTheSendsAfterIt( )
    {
        using var helper = new StandInTool( "printf '%s\\n' \"$*\" >> \"$0.calls\"\nprintf '73\\n'\n" );
        var reports = 0;
        var problem = new InvalidOperationException( "The first report failed." );
        var notification = new ReplacingDesktopNotification( helper.Path, HelperTimeoutSeconds, _ =>
        {
            if ( Interlocked.Increment( ref reports ) == 1 )
            {
                throw problem;
            }
        } );

        var first = notification.ShowAsync( "Show overlay", "Screenshot", TestContext.Current.CancellationToken );
        var second = notification.ShowAsync( "Show overlay", "Image import", TestContext.Current.CancellationToken );

        Assert.Same( problem, await Assert.ThrowsAsync<InvalidOperationException>( ( ) => first ) );
        await second;

        var calls = File.ReadAllLines( helper.Path + ".calls" );
        Assert.Equal( 2, calls.Length );
        Assert.Contains( "Image import", calls[1], StringComparison.Ordinal );
        Assert.Equal( 2, reports );
    }

    [Fact]
    public void ATimedOutSendIsNotARejectedOptionEvenWhenItsErrorNamesOne( )
    {
        var timedOut = new ProcessResult( -1, [], "Unknown option --print-id", ProcessFailure.Timeout );
        var rejected = new ProcessResult( 1, [], "Unknown option --print-id" );

        Assert.False( ReplacingDesktopNotification.RejectedReplacementOption( timedOut ) );
        Assert.True( ReplacingDesktopNotification.RejectedReplacementOption( rejected ) );
    }
}
