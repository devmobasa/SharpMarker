using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling.Tests;

public sealed class MacPreviewSmokeTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SmokeArgumentsRequireExplicitBundleAndNewOutput( bool screen )
    {
        var invocation = CliCommands.Parse( "mac-preview", "smoke" );
        string[] args = ["--app", "/tmp/candidate.app", "--output", "/tmp/evidence"];
        var options = CliCommands.Options( invocation, screen ? [.. args, "--with-screen"] : args );

        Assert.Equal( "/tmp/candidate.app", options.Require( "--app" ) );
        Assert.Equal( "/tmp/evidence", options.Require( "--output" ) );
        Assert.Equal( screen, options.Has( "--with-screen" ) );
        Assert.Throws<ArgumentException>( ( ) => CliCommands.Options( invocation, ["--app", "app"] ) );
        Assert.Throws<ArgumentException>( ( ) => CliCommands.Options( invocation, [.. args, "--runs", "2"] ) );
    }

    [Fact]
    public void EveryPhaseHasAnExactOrderedContract( )
    {
        Assert.Equal( ["draw-history", "toolbar-save", "session-save"], MacSmokeProtocol.PhaseSteps( "prepare" ) );
        Assert.Equal( ["toolbar-relaunch", "session-relaunch", "export-png", "export-pdf", "export-svg", "import-pdf", "replay-gif"],
            MacSmokeProtocol.PhaseSteps( "verify" ) );
        Assert.Equal( ["recovery-checkpoint"], MacSmokeProtocol.PhaseSteps( "checkpoint" ) );
        Assert.Equal( ["recovery-relaunch"], MacSmokeProtocol.PhaseSteps( "recover" ) );
        Assert.Equal( ["screen-capture", "screen-text", "screen-colour", "screen-recording"], MacSmokeProtocol.PhaseSteps( "screen" ) );
    }

    [Fact]
    public void AggregationFailsClosedForMissingDuplicateReorderedOrUnknownEvents( )
    {
        var good = Events( );
        Assert.True( MacPreviewSmokeReport.Aggregate( good, withScreen: false ).Passed );
        Assert.False( MacPreviewSmokeReport.Aggregate( good[1..], false ).Passed );
        Assert.False( MacPreviewSmokeReport.Aggregate( [.. good, good[0]], false ).Passed );
        Assert.False( MacPreviewSmokeReport.Aggregate( [good[1], good[0], .. good[2..]], false ).Passed );
        Assert.False( MacPreviewSmokeReport.Aggregate( [.. good, new( "invented", "pass", "ok" )], false ).Passed );
    }

    [Theory]
    [InlineData( "fail", "failure", false )]
    [InlineData( "skip", "not implemented", false )]
    [InlineData( "pass", "", false )]
    [InlineData( "unknown", "ok", false )]
    [InlineData( "pass", "restored", true )]
    public void MandatoryStepsCannotDisappearBehindSkipOrEmptyReasons( string status, string reason, bool passed )
    {
        var events = Events( );
        events[0] = events[0] with { Status = status, Reason = reason };

        Assert.Equal( passed, MacPreviewSmokeReport.Aggregate( events, false ).Passed );
    }

    [Fact]
    public void ScreenChecksAreOnlyOptionalWithoutExplicitFlag( )
    {
        Assert.True( MacPreviewSmokeReport.Aggregate( Events( ), false ).Passed );
        Assert.False( MacPreviewSmokeReport.Aggregate( Events( ), true ).Passed );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void ProcessIsolationOverridesInheritedHomeAndProfileLocations( )
    {
        var start = MacPreviewSmokeCheck.CreateStart( "/tmp/app", "/tmp/owned", "prepare", software: true );

        Assert.Equal( "/tmp/owned/home", start.Environment["HOME"] );
        Assert.Equal( "/tmp/owned/home", start.Environment["CFFIXED_USER_HOME"] );
        Assert.Contains( "--software", start.ArgumentList );
        Assert.Contains( "/tmp/owned/profile", start.ArgumentList );
        Assert.False( start.UseShellExecute );
    }

    private static MacSmokeEvent[] Events( ) => MacSmokeProtocol.Steps
        .Select( step => new MacSmokeEvent( step, step.StartsWith( "screen-", StringComparison.Ordinal ) ? "skip" : "pass", "reason" ) )
        .ToArray( );
}
