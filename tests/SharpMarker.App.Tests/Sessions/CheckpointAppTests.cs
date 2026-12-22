using Microsoft.Extensions.Logging;
using SharpMarker.App;
using SharpMarker.App.Logging;

namespace SharpMarker.App.Tests;

public sealed class CheckpointAppTests
{
    [Fact]
    public void OutOfMemoryNestedInsideAggregatesRemainsFatal( )
    {
        Assert.True( FailurePolicy.IsOutOfMemory( new AggregateException( new IOException( ), new AggregateException( new OutOfMemoryException( ) ) ) ) );
        Assert.False( FailurePolicy.IsOutOfMemory( new AggregateException( new IOException( ) ) ) );
    }

    [Fact]
    public void FullLogDeviceCannotKillDrawingOrDisposal( )
    {
        using var provider = new FileLoggerProvider( "/dev/full", LogLevel.Information, TimeProvider.System );
        var logger = provider.CreateLogger( "regression" );
        logger.LogError( "A full device should stop file logging only." );
        logger.LogError( "Subsequent writes must not retry the broken log at once." );
    }

    [Theory]
    [InlineData( "--version", "--invalid", 2 )]
    [InlineData( "--help", "--active", 0 )]
    public void InformationalOptionsStillValidateOtherArguments( string option, string extra, int code ) =>
        Assert.Equal( code, Program.Main( [option, extra] ) );

    [Fact]
    public void RelativeConfigIsResolvedAtLaunch( ) =>
        Assert.Equal( Path.GetFullPath( "chosen.json" ), LaunchOptions.Parse( ["--active", "--config", "chosen.json"] )
            .Config );
}
