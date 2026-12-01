using System.Runtime.Versioning;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Unix" )]
public sealed class PrivateDirectoryTests
{
    [Fact]
    public void AUserOwnedSymlinkedStateDirectoryIsAcceptedAndItsTargetMadePrivate( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-private-directory-" ).FullName;

        try
        {
            var target = Directory.CreateDirectory( Path.Combine( root, "wayscriber" ) ).FullName;

            File.SetUnixFileMode( target,
                UnixFileMode.UserRead |
                UnixFileMode.UserWrite |
                UnixFileMode.UserExecute |
                UnixFileMode.GroupRead |
                UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead |
                UnixFileMode.OtherExecute );

            var link = Path.Combine( root, "state" );
            Directory.CreateSymbolicLink( link, target );
            FileOperations.Durable.CreatePrivateDirectory( link );
            Assert.NotNull( new DirectoryInfo( link ).LinkTarget );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode( target ) );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }
}
