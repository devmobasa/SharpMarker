using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class WaylandSessionEnvironmentTests
{
    [Theory]
    [InlineData( "xdg", "XdgShell" )]
    [InlineData( "layer", "LayerShell" )]
    [InlineData( null, "Auto" )]
    public void TheWayscriberShellOverrideChoosesTheShell( string? requested, string expected )
    {
        var previous = Environment.GetEnvironmentVariable( Shell );
        try
        {
            Environment.SetEnvironmentVariable( Shell, requested );

            Assert.Equal( expected, WaylandSessionEnvironment.CaptureCurrent( ).ShellPreference.ToString( ) );
        }
        finally
        {
            Environment.SetEnvironmentVariable( Shell, previous );
        }
    }

    private const string Shell = "WAYSCRIBER_WAYLAND_SHELL";
}
