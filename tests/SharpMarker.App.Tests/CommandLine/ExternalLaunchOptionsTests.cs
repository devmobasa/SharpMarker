using SharpMarker.App;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.App.Tests;

public sealed class ExternalLaunchOptionsTests
{
    [Theory]
    [InlineData( "--do" )]
    [InlineData( "--daemon-action" )]
    public void BothSpellingsCarryTheSameCommandArgumentAndOrigin( string flag )
    {
        var options = LaunchOptions.Parse( [flag, "palette.palette-board", "value=3", "--origin", "agent", "--json"] );

        Assert.Equal( "palette.palette-board", options.RemoteCommand );
        Assert.Equal( "3", options.RemoteValue );
        Assert.Equal( ExternalCommandOrigin.Agent, options.RemoteOrigin );
        Assert.True( options.Json );
    }

    [Fact]
    public void ExternalCommandsDefaultToCliOrigin( )
    {
        var options = LaunchOptions.Parse( ["--do=toggle_help"] );

        Assert.Equal( "toggle_help", options.RemoteCommand );
        Assert.Equal( ExternalCommandOrigin.Cli, options.RemoteOrigin );
    }

    [Theory]
    [InlineData( "--origin", "cli" )]
    [InlineData( "--do", "toggle_help", "--origin", "external" )]
    [InlineData( "--do", "toggle_help", "other=value" )]
    [InlineData( "--do", "toggle_help", "value=1", "value=2" )]
    [InlineData( "--do", "toggle_help", "--toggle" )]
    [InlineData( "--daemon-action", "toggle_help", "--do", "toggle_help" )]
    public void MalformedRequestsFailAtTheCommandLine( params string[] arguments )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );
    }
}
