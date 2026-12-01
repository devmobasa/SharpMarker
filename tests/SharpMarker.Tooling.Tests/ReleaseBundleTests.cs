using System.Text;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ReleaseBundleTests
{
    [Theory]
    [InlineData( "file" )]
    [InlineData( "directory" )]
    [InlineData( "symlink" )]
    [InlineData( "manifest-link" )]
    [Trait( "Category", "Linux" )]
    public void UnexpectedFilesDirectoriesAndLinksPreventPruning( string extra )
    {
        using var work = new Workspace( );
        work.Write( ReleaseBundle.Marker, "" );
        var binary = work.Write( "wayscriber", "app" );
        ReleaseBundle.Record( work.Root );
        switch ( extra )
        {
            case "file":
                work.Write( "owner-note", "retain" );

                break;
            case "directory":
                Directory.CreateDirectory( Path.Combine( work.Root, "owner-data" ) );

                break;
            case "symlink":
                File.CreateSymbolicLink( Path.Combine( work.Root, "alias" ), binary );

                break;
            default:
                var manifest = Path.Combine( work.Root, ReleaseBundle.Manifest );
                File.Move( manifest, manifest + ".original" );
                File.CreateSymbolicLink( manifest, manifest + ".original" );

                break;
        }

        Assert.False( ReleaseBundle.Verify( work.Root ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void IntegrationQuotesBothParsingLayersWithoutInstallingAnything( )
    {
        using var work = new Workspace( );
        ReleaseBundle.Integration( work.Root, "/tmp/prefix with spaces/$\"%`\\/wayscriber" );
        Assert.Equal(
            "[Desktop Entry]\nType=Application\nName=Wayscriber\nComment=Draw and annotate on Wayland\n" +
            "GenericName=Screen Annotation\nKeywords=draw;annotate;screenshot;whiteboard;wayland;\n" +
            "Comment[zh_CN]=在 Wayland 桌面上绘图和标注\nGenericName[zh_CN]=屏幕标注\n" +
            "Keywords[zh_CN]=绘图;标注;截图;白板;draw;annotate;screenshot;whiteboard;wayland;\n" +
            "Exec=\"/tmp/prefix with spaces/\\\\$\\\\\"%%\\\\`\\\\\\\\/wayscriber\" --active\n" +
            "Terminal=false\nCategories=Graphics;Utility;\nStartupNotify=false\n",
            File.ReadAllText( Path.Combine( work.Root, "integration/wayscriber.desktop" ) ) );

        var service = File.ReadAllText( Path.Combine( work.Root, "integration/wayscriber.service" ) );
        Assert.Contains( "ExecStart=\"/tmp/prefix with spaces/$\\\"%%`\\\\/wayscriber\" --daemon\n", service );
        Assert.DoesNotContain( "systemctl", service );
        Assert.Throws<ArgumentException>( ( ) => ReleaseBundle.Integration( work.Root, "/tmp/invalid\ncommand" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ManifestIsByteIdenticalToTheRecordedPythonReleaseAndStillVerifiesIt( )
    {
        using var work = new Workspace( );
        work.Write( ReleaseBundle.Marker, "" );
        work.Write( "wayscriber", "app\n" );
        work.Write( "configurator/SharpMarker.Configurator", "companion\n" );
        work.Write( "licenses/café-😀.txt", "notice\n" );
        Directory.CreateDirectory( Path.Combine( work.Root, "empty" ) );
        var reference = Recorded( "python-release-manifest.json" );
        File.WriteAllBytes( Path.Combine( work.Root, ReleaseBundle.Manifest ), reference );
        Assert.True( ReleaseBundle.Verify( work.Root ) );
        ReleaseBundle.Record( work.Root );
        Assert.Equal( reference, File.ReadAllBytes( Path.Combine( work.Root, ReleaseBundle.Manifest ) ) );
        work.Write( "configurator/SharpMarker.Configurator", "changed" );
        Assert.False( ReleaseBundle.Verify( work.Root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void NestedPathsSortByComponentLikePythonPathlibBeforeDashDotAndSpaceSiblings( )
    {
        using var work = new Workspace( );
        work.Write( ReleaseBundle.Marker, "" );
        work.Write( "wayscriber", "app\n" );
        work.Write( "x/inner", "inner\n" );
        work.Write( "x/sub/deep", "deep\n" );
        work.Write( "x/sub-a/file", "sub dash\n" );
        work.Write( "x/sub.b", "sub dot\n" );
        work.Write( "x y/file", "space\n" );
        work.Write( "x-dir/file", "dir dash\n" );
        work.Write( "x-y", "dash\n" );
        work.Write( "x.z", "dot\n" );
        work.Write( "x0/file", "zero\n" );
        Directory.CreateDirectory( Path.Combine( work.Root, "x.d" ) );
        var reference = Recorded( "python-release-nested-manifest.json" );
        File.WriteAllBytes( Path.Combine( work.Root, ReleaseBundle.Manifest ), reference );

        Assert.True( ReleaseBundle.Verify( work.Root ) );
        ReleaseBundle.Record( work.Root );
        Assert.Equal( reference, File.ReadAllBytes( Path.Combine( work.Root, ReleaseBundle.Manifest ) ) );
    }

    /// <summary>
    /// A manifest the Python installer recorded before the app took Wayscriber's name, with its release marker and overlay given the names a
    /// release has now. Only those two names change; the order, escapes and layout stay the recorded bytes.
    /// </summary>
    private static byte[] Recorded( string fixture )
    {
        var text = File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures", fixture ) );
        var renamed = text
            .Replace( "\".sharpmarker-next-release\"", "\"" + ReleaseBundle.Marker + "\"", StringComparison.Ordinal )
            .Replace( "\"sharpmarker-next\"", "\"wayscriber\"", StringComparison.Ordinal );

        return new UTF8Encoding( false ).GetBytes( renamed );
    }
}
