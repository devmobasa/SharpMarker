using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ReleaseChecksumsTests
{
    private const string First = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private const string Second = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    [Fact]
    public void ReadsSha256sumLinesInTextAndBinaryMode( )
    {
        var checksums = ReleaseChecksums.Parse( $"{First}  wayscriber-v1.2.3-linux-x86_64.tar.gz\n{Second} *sharpmarker_1.2.3_amd64.deb\n" );

        Assert.Equal( First, checksums.Find( "wayscriber-v1.2.3-linux-x86_64.tar.gz" ) );
        Assert.Equal( Second, checksums.Require( "sharpmarker_1.2.3_amd64.deb" ) );
        Assert.Null( checksums.Find( "manifest.json" ) );
    }

    [Fact]
    public void AMissingFileIsNamed( )
    {
        var checksums = ReleaseChecksums.Parse( $"{First}  a.tar.gz\n" );

        var error = Assert.Throws<InvalidDataException>( ( ) => checksums.Require( "b.tar.gz" ) );

        Assert.Equal( "checksums.txt does not list b.tar.gz", error.Message );
    }

    [Theory]
    [InlineData( "0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef  a.tar.gz" )]
    [InlineData( "0123456789abcdef  a.tar.gz" )]
    [InlineData( "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef a.tar.gz" )]
    [InlineData( "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  dist/a.tar.gz" )]
    [InlineData( "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  a.tar.gz\n" +
                 "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210  a.tar.gz" )]
    public void AnythingButOneSha256sumLinePerPublishedFileIsRefused( string text )
    {
        Assert.Throws<InvalidDataException>( ( ) => ReleaseChecksums.Parse( text ) );
    }

    [Fact]
    public void AFileHashesAsSha256sumPrintsIt( )
    {
        using var folder = new Workspace( );

        Assert.Equal( "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", ReleaseChecksums.Hash( folder.Write( "empty", "" ) ) );
    }
}
