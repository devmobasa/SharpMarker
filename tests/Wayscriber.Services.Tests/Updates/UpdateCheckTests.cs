using Wayscriber.Services.Updates;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class UpdateCheckTests : IDisposable
{
    private const string Build = "1111111111111111111111111111111111111111";

    private const string Newer = "2222222222222222222222222222222222222222";

    private readonly string _checkout = Directory.CreateTempSubdirectory( "sm-update-checkout-" ).FullName;

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task MatchingMainIsUpToDate( )
    {
        using var git = Git( $"printf '{Build}\\trefs/heads/main\\n'" );

        var result = await Check( git )
            .RunAsync( TestContext.Current.CancellationToken );

        Assert.Equal( "Wayscriber is up to date (1111111).", result.Feedback.Format( UiText.English ) );
        Assert.Null( result.Available );
        Assert.False( result.Failed );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task DifferentMainNamesTheRevisionAndTheCheckoutToInstallFrom( )
    {
        using var git = Git( $"printf '{Newer}\\trefs/heads/main\\n'" );

        var result = await Check( git )
            .RunAsync( TestContext.Current.CancellationToken );

        Assert.Equal( Newer, result.Available );
        var expected = $"An update is available: main is at 2222222, this build is 1111111. Run install-local.sh in {_checkout}.";
        Assert.Equal( expected, result.Feedback.Format( UiText.English ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TheCheckAsksOnlyForMainWithPromptsOff( )
    {
        using var git = Git( $"printf '%s|%s|%s\\n' \"$*\" \"$GIT_TERMINAL_PROMPT\" \"$GIT_ASKPASS\" > \"$0.args\"; printf '{Build}\\trefs/heads/main\\n'" );

        await Check( git )
            .RunAsync( TestContext.Current.CancellationToken );

        Assert.Equal( $"-C {_checkout} ls-remote --heads origin main|0|true", File
            .ReadAllText( git.Path + ".args" )
            .Trim( ) );
    }

    [Theory]
    [InlineData( "echo 'fatal: Could not read from remote repository.' >&2; exit 128", "Update check failed: fatal: Could not read from remote repository." )]
    [InlineData( "exit 0", "Update check failed: the repository has no main branch." )]
    [InlineData( "printf 'not-a-revision\\trefs/heads/main\\n'", "Update check failed: the repository has no main branch." )]
    [Trait( "Category", "Linux" )]
    public async Task FailuresAreReportedNotThrown( string script, string message )
    {
        using var git = Git( script );

        var result = await Check( git )
            .RunAsync( TestContext.Current.CancellationToken );

        Assert.True( result.Failed );
        Assert.Equal( message, result.Feedback.Format( UiText.English ) );
    }

    [Fact]
    public async Task UnknownProvenanceIsUnavailable( )
    {
        using var git = Git( "exit 1" );

        var noRevision = await new UpdateCheck( _checkout, null, git.Path ).RunAsync( TestContext.Current.CancellationToken );
        var noCheckout = await new UpdateCheck( Path.Combine( _checkout, "gone" ), Build, git.Path ).RunAsync( TestContext.Current.CancellationToken );

        Assert.True( noRevision.Failed && noCheckout.Failed );
        Assert.StartsWith( "Update check unavailable", noRevision.Feedback.Format( UiText.English ), StringComparison.Ordinal );
        Assert.StartsWith( "Update check unavailable", noCheckout.Feedback.Format( UiText.English ), StringComparison.Ordinal );
        Assert.False( File.Exists( git.Path + ".calls" ) );
    }

    public static TheoryData<string, string?> RecordedCheckoutCases( )
    {
        var absolute = Path.GetFullPath( Path.Combine( Path.GetTempPath( ), "wayscriber-checkout" ) );

        return new( )
        {
            { absolute + "\n", absolute },
            { "relative/checkout", null },
            { "", null }
        };
    }

    [Theory]
    [MemberData( nameof( RecordedCheckoutCases ) )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TheRecordedCheckoutMustBeAnAbsolutePath( string text, string? expected )
    {
        File.WriteAllText( Path.Combine( _checkout, UpdateCheck.CheckoutFile ), text );

        Assert.Equal( expected, UpdateCheck.RecordedCheckout( _checkout ) );
        Assert.Null( UpdateCheck.RecordedCheckout( Path.Combine( _checkout, "missing" ) ) );
    }

    [Fact]
    public void AutomaticChecksAreRateLimitedAndAnnounceEachRevisionOnce( )
    {
        var path = Path.Combine( _checkout, "update-check" );
        var now = DateTimeOffset.FromUnixTimeSeconds( 1_800_000_000 );
        Assert.True( UpdateCheckRecord
            .Load( path )
            .Due( now, 24 ) );

        UpdateCheckRecord
            .Load( path )
            .Save( now, Newer );

        UpdateCheckRecord
            .Load( path )
            .Save( now, null );

        var record = UpdateCheckRecord.Load( path );

        Assert.Equal( Newer, record.Announced );
        Assert.False( record.Due( now.AddHours( 23 ), 24 ) );
        Assert.True( record.Due( now.AddHours( 24 ), 24 ) );
        Assert.True( record.Due( now.AddHours( -1 ), 24 ) );
    }

    public void Dispose( ) => Directory.Delete( _checkout, true );

    private UpdateCheck Check( StandInTool git ) => new( _checkout, Build, git.Path );

    private static StandInTool Git( string script ) => new( "printf 'call\\n' >> \"$0.calls\"\n" + script );
}
