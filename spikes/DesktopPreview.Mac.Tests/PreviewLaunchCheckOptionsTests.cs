using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The launch check runs only in the isolated root it names, never against the owner's home.</summary>
public sealed class PreviewLaunchCheckOptionsTests
{
    private const string Root = "/tmp/wayscriber-launch-test";

    [Fact]
    public void TheRootsOwnHomeIsAccepted( ) =>
        PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, Root, MacPreviewProtocol.SoftwareOption], $"{Root}/home" );

    [Theory]
    [InlineData( "/Users/owner" )]
    [InlineData( "" )]
    [InlineData( "/tmp/wayscriber-launch-test" )]
    public void AnyOtherHomeIsRefused( string home )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, Root], home ) );

        Assert.Equal( "The launch check runs only in its isolated root: HOME must be ROOT/home.", error.Message );
    }

    [Theory]
    [InlineData( "--launch-check" )]
    [InlineData( "--launch-check", "/tmp/wayscriber-launch-test", "--windowed" )]
    public void ARootIsRequiredAndOnlySoftwareMayBeAdded( params string[] args ) =>
        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( args, $"{Root}/home" ) );
}
