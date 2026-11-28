using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class HyprlandBindClassificationTests
{
    [Theory]
    [InlineData( "wayscriber", true )]
    [InlineData( "/opt/bin/wayscriber", true )]
    [InlineData( "/opt/lib/wayscriber/releases/release.A/wayscriber", true )]
    [InlineData( "'/opt/My App/wayscriber'", true )]
    [InlineData( "wayscriber-helper", false )]
    [InlineData( "other-wayscriber", false )]
    [InlineData( "/opt/wayscriber/other", false )]
    public void ExactLauncherFileNamesAreOursAndSimilarNamesAreForeign( string executable, bool ours )
    {
        var bind = new HyprlandBind { Dispatcher = "exec", Arg = executable + " --daemon-toggle" };

        Assert.Equal( ours, bind.RunsSharpMarker );
    }
}
