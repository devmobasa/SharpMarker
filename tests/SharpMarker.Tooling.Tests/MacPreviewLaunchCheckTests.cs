using SharpMarker.Config;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>
/// The launch check passes only an app that quit by itself with success, wrote no error and wrote the ready line on a line of its own.
/// </summary>
public sealed class MacPreviewLaunchCheckTests
{
    [Theory]
    [InlineData( 0, true, false, "", null, true )]
    [InlineData( 1, true, false, "", null, false )]
    [InlineData( 0, false, false, "", null, false )]
    [InlineData( 0, true, false, "Unhandled exception", null, false )]
    [InlineData( 0, true, true, "", null, false )]
    [InlineData( 0, true, false, "", "The app could not start.", false )]
    public void ReadinessNeedsTheReadyLineACleanExitNoErrorsAndNoTimeout( int code, bool said, bool timedOut, string errors, string? failure,
        bool expected )
    {
        var output = said ? $"Wayscriber 0.1\n{MacPreviewProtocol.LaunchReady}\n" : "Wayscriber 0.1\n";
        var attempt = new MacPreviewLaunchCheck.LaunchAttempt( code, output, errors, timedOut, failure, true );

        var ready = MacPreviewLaunchCheck.IsReady( attempt );

        Assert.Equal( expected, ready );
    }

    /// <summary>An error still held in an open stream would be missed, so an incomplete drain fails the check.</summary>
    [Fact]
    public void AnIncompleteDrainIsNotReady( )
    {
        var attempt = new MacPreviewLaunchCheck.LaunchAttempt( 0, $"{MacPreviewProtocol.LaunchReady}\n", "", false, null, false );

        var ready = MacPreviewLaunchCheck.IsReady( attempt );

        Assert.False( ready );
    }

    [Fact]
    public void TheReadyLineMustStandAlone( )
    {
        var attempt = new MacPreviewLaunchCheck.LaunchAttempt( 0, $"echo {MacPreviewProtocol.LaunchReady} later\n", "", false, null, true );

        var ready = MacPreviewLaunchCheck.IsReady( attempt );

        Assert.False( ready );
    }

    [Fact]
    public void TheAppAcceptsTheLaunchCheckOptionAsItsProtocolSpellsIt( ) =>
        Assert.Equal( "--launch-check", MacPreviewProtocol.LaunchCheckOption );
}
