using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class HelperBuilderTests
{
    [Fact]
    public void HelperSelectionIsTypedAndNumericOrUnknownNamesAreRefused( )
    {
        Assert.Equal( new[] { HelperKind.Pointer, HelperKind.Ime }, HelperBuilder.Select( null ) );
        Assert.Equal( new[] { HelperKind.Pointer }, HelperBuilder.Select( "pointer" ) );
        Assert.Throws<ArgumentException>( ( ) => HelperBuilder.Select( "0" ) );
        Assert.Throws<ArgumentException>( ( ) => HelperBuilder.Select( "typo" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task BothNativeHelpersBuildAsExecutablesWithoutConnectingToADisplay( )
    {
        using var work = new Workspace( );
        var pointer = await HelperBuilder.Build( Workspace.Repository, Path.Combine( work.Root, "pointer" ), HelperKind.Pointer,
            TestContext.Current.CancellationToken );

        var ime = await HelperBuilder.Build( Workspace.Repository, Path.Combine( work.Root, "ime" ), HelperKind.Ime, TestContext.Current.CancellationToken );
        foreach ( var path in new[] { pointer, ime } )
        {
            Assert.Equal( new byte[] { 127, 69, 76, 70 }, File
                .ReadAllBytes( path )
                .Take( 4 ) );

            Assert.True( (LinuxFiles.Read( path )
                              .Mode &
                          0x49) !=
                         0 );
        }
    }

    [Fact]
    public async Task UnknownHelperIsRefusedBeforeCreatingAnyOutput( )
    {
        using var work = new Workspace( );
        var output = Path.Combine( work.Root, "absent" );
        await Assert.ThrowsAsync<ArgumentException>( ( ) => HelperBuilder.Build( Workspace.Repository, output, ( HelperKind ) 99,
            TestContext.Current.CancellationToken ) );

        Assert.False( Directory.Exists( output ) );
    }
}
