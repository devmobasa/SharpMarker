using SharpMarker.Config;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>The launch check passes only an app that said its panel was ready, wrote no error and quit with success.</summary>
public sealed class MacPreviewLaunchCheckTests
{
    [Theory]
    [InlineData( 0, true, "", true )]
    [InlineData( 1, true, "", false )]
    [InlineData( 0, false, "", false )]
    [InlineData( 0, true, "Unhandled exception", false )]
    public void ReadinessNeedsTheReadyLineACleanExitAndNoErrors( int code, bool said, string errors, bool expected )
    {
        var output = said ? $"Wayscriber 0.1\n{MacPreviewProtocol.LaunchReady}\n" : "Wayscriber 0.1\n";

        var ready = MacPreviewLaunchCheck.IsReady( code, output, errors );

        Assert.Equal( expected, ready );
    }

    [Fact]
    public void TheAppAcceptsTheLaunchCheckOptionAsItsProtocolSpellsIt( ) =>
        Assert.Equal( "--launch-check", MacPreviewProtocol.LaunchCheckOption );
}
