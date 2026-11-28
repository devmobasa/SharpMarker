namespace SharpMarker.DesktopPreview.Tests;

public sealed class ReplayEncoderTests
{
    [Theory]
    [InlineData( true, "/opt/homebrew/bin/ffmpeg" )]
    [InlineData( false, "ffmpeg" )]
    public void FinderLaunchCanFindTheInstalledArm64EncoderWithoutAShellPath( bool installed, string expected )
    {
        var executable = PreviewReplayEncoder.Resolve( path => installed && path == "/opt/homebrew/bin/ffmpeg" );

        Assert.Equal( expected, executable );
    }
}
