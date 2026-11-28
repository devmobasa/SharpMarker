using System.Text;
using SharpMarker.TestSupport;
using Xunit.Sdk;

namespace SharpMarker.Tooling.Tests;

public sealed class GoldenFileTests : IDisposable
{
    private const string Owner = "Owner";

    private const string Member = "Member";

    private readonly string _directory = Directory.CreateTempSubdirectory( "golden-file-" ).FullName;

    private string Source => Path.Combine( _directory, "Owner.cs" );

    private string Verified => Path.Combine( _directory, "Owner.Member.verified.txt" );

    private string Received => Path.Combine( _directory, "Owner.Member.received.txt" );

    public void Dispose( ) => Directory.Delete( _directory, recursive: true );

    [Fact]
    public void AMarkedCarriageReturnGoldenMatchesPlainTextAndRemovesAStaleReceivedFile( )
    {
        File.WriteAllText( Verified, "a\r\nb ", new UTF8Encoding( encoderShouldEmitUTF8Identifier: true ) );
        File.WriteAllText( Received, "stale" );

        GoldenFile.AssertMatches( "a\nb ", Owner, Member, Source );

        Assert.False( File.Exists( Received ) );
    }

    [Fact]
    public void AMismatchFailsAndWritesTheActualTextAsAMarkedReceivedFile( )
    {
        File.WriteAllText( Verified, "old" );

        Assert.Throws<EqualException>( ( ) => GoldenFile.AssertMatches( "new\r\nline", Owner, Member, Source ) );

        byte[] expected = [0xEF, 0xBB, 0xBF, .. "new\nline"u8];
        Assert.Equal( expected, File.ReadAllBytes( Received ) );
    }

    [Fact]
    public void AMissingGoldenFailsEvenForEmptyText( )
    {
        Assert.Throws<TrueException>( ( ) => GoldenFile.AssertMatches( "", Owner, Member, Source ) );

        Assert.True( File.Exists( Received ) );
    }
}
