using System.Reflection;
using SharpMarker.Config;
using SharpMarker.WindowsLauncher;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>The names a Windows user sees for the installed app, its default folder and its profile. These run on any host.</summary>
public sealed class WindowsPreviewLayoutTests
{
    [Fact]
    public void TheLauncherItsAppsAndItsFoldersCarryTheProductName( )
    {
        var local = Path.Combine( Path.GetTempPath( ), "Local" );

        Assert.Equal( "Wayscriber", BuildInfo.ProductName );
        Assert.Equal( "Wayscriber.exe", WindowsPreviewLayout.LauncherFile );
        Assert.Equal( "wayscriber.exe", WindowsPreviewLayout.PreviewFile );
        Assert.Equal( "wayscriber-configurator.exe", WindowsPreviewLayout.CompanionFile );
        Assert.Equal( BuildInfo.ProductName, typeof( WindowsPreviewLayout ).Assembly.GetName( ).Name );
        Assert.Equal( BuildInfo.ProductName, typeof( ProofOptions ).Assembly.GetCustomAttribute<AssemblyTitleAttribute>( )?.Title );
        Assert.Equal( Path.Combine( local, "Programs", "Wayscriber" ), WindowsPreviewLayout.DefaultRoot( local ) );
        Assert.Equal( "Wayscriber", WindowsProfileNames.Folder );
    }
}
