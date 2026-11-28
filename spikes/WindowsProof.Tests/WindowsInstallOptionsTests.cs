using SharpMarker.WindowsLauncher;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>The installer's options. These run on any host.</summary>
public sealed class WindowsInstallOptionsTests
{
    [Fact]
    public void TheInstallerTakesItsFolderAnywhereAmongItsCommandWords( )
    {
        var options = WindowsInstallOptions.Parse( ["install", "bundle", "--root", @"D:\New"] );

        Assert.Equal( ["install", "bundle"], options.Command );
        Assert.Equal( @"D:\New", options.Root );
        var startup = WindowsInstallOptions.Parse( ["--root", @"D:\New", "startup", "enable"] );
        Assert.Equal( ["startup", "enable"], startup.Command );
        Assert.Equal( @"D:\New", startup.Root );
        Assert.Null( WindowsInstallOptions.Parse( ["startup", "status"] ).Root );
        Assert.Equal( ["rollback"], WindowsInstallOptions.Parse( ["rollback", "--root", "D:"] ).Command );
    }

    /// <summary>A folder option without its folder or given twice is refused, and so is any other option, such as the removed --legacy-root.</summary>
    [Theory]
    [InlineData( "install", "bundle", "--root" )]
    [InlineData( "install", "bundle", "--root", "--root", "D:" )]
    [InlineData( "--root", "D:", "--root", "E:", "active" )]
    [InlineData( "install", "bundle", "--legacy-root", @"D:\Old" )]
    [InlineData( "startup", "enable", "--legacy-root", @"D:\Old" )]
    public void TheInstallerRefusesAFolderOptionWithoutItsFolderTwiceOrAnUnknownOption( params string[] arguments ) =>
        Assert.Throws<ArgumentException>( ( ) => WindowsInstallOptions.Parse( arguments ) );
}
