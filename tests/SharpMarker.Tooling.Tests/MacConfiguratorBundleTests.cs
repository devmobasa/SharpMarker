using System.Reflection;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class MacConfiguratorBundleTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void BundleStagesTheCompanionAndItsNativeDependenciesInItsOwnCodeDirectory( bool publishedLicenses )
    {
        using var folder = new TemporaryDirectory( );
        var publish = Path.Combine( folder.Root, "publish" );
        var companion = Path.Combine( publish, "companion" );
        Directory.CreateDirectory( companion );
        var executable = Convert.FromHexString( "CFFAEDFE0C00000100000000" );
        File.WriteAllBytes( Path.Combine( publish, "SharpMarker.DesktopPreview.Mac" ), executable );
        File.WriteAllBytes( Path.Combine( companion, "SharpMarker.Configurator" ), executable );
        File.WriteAllBytes( Path.Combine( companion, "libAvaloniaNative.dylib" ), executable );
        File.WriteAllText( Path.Combine( companion, "THIRD-PARTY-NOTICES.md" ), "Companion notices" );
        if ( publishedLicenses )
        {
            var notices = Path.Combine( companion, "licenses" );
            Directory.CreateDirectory( notices );
            File.WriteAllText( Path.Combine( notices, "Dependency.txt" ), "Published license" );
        }

        File.WriteAllText( Path.Combine( folder.Root, "Directory.Build.props" ),
            "<Project><PropertyGroup><SharpMarkerProductVersion>0.1.0</SharpMarkerProductVersion></PropertyGroup></Project>" );
        Directory.CreateDirectory( Path.Combine( folder.Root, "licenses" ) );
        File.WriteAllText( Path.Combine( folder.Root, "licenses/Dependency.txt" ), "Repository license" );
        File.WriteAllText( Path.Combine( folder.Root, "THIRD-PARTY-NOTICES.md" ), "App notices" );
        File.WriteAllText( Path.Combine( folder.Root, "LICENSE" ), "App license" );
        Directory.CreateDirectory( Path.Combine( folder.Root, "packaging/icons" ) );
        File.WriteAllText( Path.Combine( folder.Root, "packaging/icons/application.icns" ), "icon" );
        foreach ( var project in new[] { "spikes/DesktopPreview.Mac", "src/SharpMarker.Configurator" } )
        {
            var obj = Path.Combine( folder.Root, project, "obj" );
            Directory.CreateDirectory( obj );
            File.WriteAllText( Path.Combine( obj, "project.assets.json" ), "{\"packageFolders\":{},\"libraries\":{}}" );
        }

        var bundle = Path.Combine( folder.Root, "Preview.app" );
        var create = typeof( MacPreviewBundle ).GetMethod( "CreateBundle", BindingFlags.NonPublic | BindingFlags.Static );
        Assert.NotNull( create );
        create.Invoke( null, [publish, bundle, folder.Root] );

        Assert.Equal( executable, File.ReadAllBytes( Path.Combine( bundle, "Contents/MacOS/Wayscriber" ) ) );
        Assert.False( File.Exists( Path.Combine( bundle, "Contents/MacOS/SharpMarker.DesktopPreview.Mac" ) ) );
        Assert.Equal( executable, File.ReadAllBytes( Path.Combine( bundle, "Contents/MacOS/companion/wayscriber-configurator" ) ) );
        Assert.False( File.Exists( Path.Combine( bundle, "Contents/MacOS/companion/SharpMarker.Configurator" ) ) );
        Assert.Equal( executable, File.ReadAllBytes( Path.Combine( bundle, "Contents/MacOS/companion/libAvaloniaNative.dylib" ) ) );
        Assert.Equal( "icon", File.ReadAllText( Path.Combine( bundle, "Contents/Resources/AppIcon.icns" ) ) );
        Assert.Equal( "App notices", File.ReadAllText( Path.Combine( bundle, "Contents/Resources/THIRD-PARTY-NOTICES.md" ) ) );
        Assert.Equal( "App license", File.ReadAllText( Path.Combine( bundle, "Contents/Resources/LICENSE" ) ) );
        Assert.Equal( "Repository license", File.ReadAllText( Path.Combine( bundle, "Contents/Resources/licenses/Dependency.txt" ) ) );
        Assert.Equal( "Companion notices", File.ReadAllText( Path.Combine( bundle, "Contents/Resources/companion/THIRD-PARTY-NOTICES.md" ) ) );
        if ( publishedLicenses )
        {
            Assert.Equal( "Published license", File.ReadAllText( Path.Combine( bundle, "Contents/Resources/companion/licenses/Dependency.txt" ) ) );
        }
    }
}
