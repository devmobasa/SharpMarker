using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class MacPreviewStartupTests
{
    [Theory]
    [InlineData( "0" )]
    [InlineData( "51" )]
    [InlineData( "invalid" )]
    public void StartupRunCountIsBounded( string runs ) => Assert.Throws<ArgumentException>( ( ) => MacPreviewStartupCheck.ParseRuns( runs ) );

    [Fact]
    public void StartupOptionsAreSeparateFromPackagingOptions( )
    {
        var invocation = CliCommands.Parse( "mac-preview", "startup" );
        var options = CliCommands.Options( invocation, ["--app", "/tmp/preview.app", "--output", "/tmp/evidence", "--runs", "2"] );
        Assert.Equal( "/tmp/preview.app", options.Require( "--app" ) );
        Assert.Equal( 2, MacPreviewStartupCheck.ParseRuns( options.Require( "--runs" ) ) );
        Assert.Throws<ArgumentException>( ( ) => CliCommands.Options( invocation, ["--root", "/tmp/root", "--output", "/tmp/evidence"] ) );
    }
}
