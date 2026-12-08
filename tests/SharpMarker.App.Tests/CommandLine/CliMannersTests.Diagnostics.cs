namespace SharpMarker.App.Tests;

public sealed partial class CliMannersTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task LogsReadsTheNewestLinesFromTheSamePathAsTheLogger( bool custom )
    {
        var path = custom ? Path.Combine( _cli.Profile( "HOME" ), "custom.log" ) : _cli.Paths.Log;
        CommandLineTests.WriteConfig( path, "old\nnewer\nnewest\n" );

        var result = await _cli.Run( custom ? ["--logs", "--lines=2", "--log-file=~/custom.log"] : ["--logs", "-n", "2"] );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "newer\nnewest\n", result.Output );
        Assert.Empty( result.Error );
    }

    [Fact]
    public async Task MissingLogReturnsNotFoundAndSaysHowToWriteOne( )
    {
        var result = await _cli.Run( "--logs" );

        Assert.Equal( 3, result.ExitCode );
        Assert.Contains( _cli.Paths.Log, result.Error );
        Assert.Contains( "wayscriber --active --log-file", result.Error );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Theory]
    [InlineData( "--lines=-1" )]
    [InlineData( "--lines=2147483648" )]
    [InlineData( "--lines=no" )]
    [InlineData( "--active" )]
    public async Task LogOptionsCannotSkipValidationOrLaunchTheOverlay( string argument )
    {
        var result = await _cli.Run( "--logs", argument );

        Assert.Equal( 2, result.ExitCode );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Fact]
    public async Task ZeroLogLinesOmitsTheHistory( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Log, "old\n" );

        var result = await _cli.Run( "--logs", "--lines", "0" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Output );
    }
}
