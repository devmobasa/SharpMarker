using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The launch check runs only in the isolated root it names, never against the owner's home.</summary>
public sealed class PreviewLaunchCheckOptionsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "wayscriber-launch-test-" ).FullName;

    private string Home => Path.Combine( _root, "home" );

    [Fact]
    public void TheRootsOwnExistingHomeIsAccepted( )
    {
        Directory.CreateDirectory( Home );

        PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root, MacPreviewProtocol.SoftwareOption], Home, Home );
    }

    [Fact]
    public void AMissingHomeIsRefusedBecauseTheProfileWouldFallBackToARelativePath( )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root], Home, "" ) );

        Assert.Equal( "The launch check runs only in its isolated root: HOME must be ROOT/home, a new empty folder.", error.Message );
    }

    [Fact]
    public void AnotherHomeIsRefused( )
    {
        var other = Path.Combine( Path.GetTempPath( ), "owner" );

        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root], other, other ) );
    }

    [Fact]
    public void AProfileFolderOtherThanTheHomeIsRefused( )
    {
        Directory.CreateDirectory( Home );

        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root], Home, _root ) );
    }

    [Fact]
    public void AHomeThatAlreadyHoldsFilesIsRefused( )
    {
        Directory.CreateDirectory( Path.Combine( Home, ".wayscriber" ) );

        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root], Home, Home ) );
    }

    [Fact]
    public void AHomeThatLinksElsewhereIsRefused( )
    {
        Assert.SkipWhen( OperatingSystem.IsWindows( ), "Creating a directory link needs a privilege the Windows runner lacks." );

        var owner = Directory.CreateDirectory( Path.Combine( _root, "owner" ) ).FullName;
        Directory.CreateSymbolicLink( Home, owner );

        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root], Home, Home ) );
    }

    [Fact]
    public void ARootIsRequiredAndOnlySoftwareMayBeAdded( )
    {
        Directory.CreateDirectory( Home );

        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption], Home, Home ) );
        Assert.Throws<ArgumentException>( ( ) => PreviewLaunchCheckOptions.Validate( [MacPreviewProtocol.LaunchCheckOption, _root, "--windowed"], Home,
            Home ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
