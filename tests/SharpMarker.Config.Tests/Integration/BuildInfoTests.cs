using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class BuildInfoTests
{
    private const string Revision = "74fb636a51e28e8480767e1edbbb782076f13564";

    [Fact]
    public void AFullRevisionIsSplitFromTheVersionAndShortenedForReading( )
    {
        var build = BuildInfo.Parse( "0.1.0+" + Revision );

        Assert.Equal( "0.1.0", build.Version );
        Assert.Equal( Revision, build.Revision );
        Assert.Equal( "74fb636", build.ShortRevision );
        Assert.Equal( "74fb636", BuildInfoDiagnostics.CommitInvariant( build ) );
    }

    [Theory]
    [InlineData( "0.1.0-preview.2+" + Revision, "0.1.0-preview.2" )]
    [InlineData( "0.1.0-rc.1+local.build.7." + Revision, "0.1.0-rc.1" )]
    [InlineData( " 2.0.0+" + Revision + "\n", "2.0.0" )]
    public void VersionSuffixesAreKeptAndTheRevisionIsTheLastMetadataIdentifier( string informational, string version )
    {
        var build = BuildInfo.Parse( informational );

        Assert.Equal( version, build.Version );
        Assert.Equal( Revision, build.Revision );
    }

    [Fact]
    public void AnUppercaseRevisionIsStoredInLowercase( )
    {
        Assert.Equal( Revision, BuildInfo.Parse( "0.1.0+" + Revision.ToUpperInvariant( ) )
            .Revision );
    }

    [Theory]
    [InlineData( "0.1.0" )]
    [InlineData( "0.1.0+" )]
    [InlineData( "0.1.0+74fb636" )]
    [InlineData( "0.1.0+local" )]
    [InlineData( "0.1.0+" + Revision + "0" )]
    [InlineData( "0.1.0+" + Revision + ".dirty" )]
    [InlineData( "0.1.0+74fb636a51e28e8480767e1edbbb782076f1356g" )]
    public void AMissingOrUnrecognizedRevisionKeepsTheUsableVersion( string informational )
    {
        var build = BuildInfo.Parse( informational );

        Assert.Equal( "0.1.0", build.Version );
        Assert.Null( build.Revision );
        Assert.Null( build.ShortRevision );
        Assert.Equal( "Source commit unavailable", BuildInfoDiagnostics.CommitInvariant( build ) );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( "" )]
    [InlineData( "   " )]
    [InlineData( "+" + Revision )]
    [InlineData( "0.1.0 beta+" + Revision )]
    [InlineData( "0.1.0\nCommit: forged+" + Revision )]
    [InlineData( "unknown" )]
    public void TextThatIsNotAVersionIsShownAsUnknown( string? informational )
    {
        var build = BuildInfo.Parse( informational );

        Assert.Equal( "unknown", build.Version );
    }

    [Fact]
    public void AnOverlongVersionIsShownAsUnknown( )
    {
        Assert.Equal( "unknown", BuildInfo.Parse( "1." + new string( '0', 63 ) + "+" + Revision )
            .Version );

        Assert.Equal( "1." + new string( '0', 62 ), BuildInfo.Parse( "1." + new string( '0', 62 ) + "+" + Revision )
            .Version );
    }

    [Fact]
    public void DetailsCopyTheProductVersionAndCompleteRevisionAsPlainLines( )
    {
        Assert.Equal( "Wayscriber\nVersion: 0.1.0\nCommit: " + Revision, BuildInfoDiagnostics.DetailsInvariant( BuildInfo.Parse( "0.1.0+" + Revision ) ) );
        Assert.Equal( "Wayscriber\nVersion: 0.1.0\nCommit: unavailable", BuildInfoDiagnostics.DetailsInvariant( BuildInfo.Parse( "0.1.0+local" ) ) );
    }
}
