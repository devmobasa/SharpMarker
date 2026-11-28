using SharpMarker.Services.Updates;

namespace SharpMarker.Services.Tests;

/// <summary>The default feed follows whichever GitHub release page the identity names, so the Wayscriber switch moves it too.</summary>
public sealed class ReleaseIdentityTests
{
    [Theory]
    [InlineData( "https://github.com/devmobasa/sharpmarker-next/releases", "https://api.github.com/repos/devmobasa/sharpmarker-next/releases/latest" )]
    [InlineData( "https://github.com/devmobasa/wayscriber/releases", "https://api.github.com/repos/devmobasa/wayscriber/releases/latest" )]
    public void AGitHubReleasePageGivesItsLatestReleaseFeed( string page, string feed )
    {
        Assert.Equal( feed, ReleaseIdentity.FeedOf( page ) );
    }

    [Theory]
    [InlineData( "https://wayscriber.com/releases" )]
    [InlineData( "https://github.com/devmobasa/releases" )]
    [InlineData( "https://github.com/devmobasa/wayscriber/tags" )]
    [InlineData( "https://github.com/a/b/c/releases" )]
    public void AnyOtherPageIsRefused( string page )
    {
        Assert.Throws<ArgumentException>( ( ) => ReleaseIdentity.FeedOf( page ) );
    }

    [Fact]
    public void TheBuildEmbedsTheCommittedIdentitysReleasePage( )
    {
        Assert.Equal( ReleaseFeedIdentityTests.CommittedReleasePage( ), ReleaseIdentity.Page );
        Assert.Equal( ReleaseIdentity.FeedOf( ReleaseFeedIdentityTests.CommittedReleasePage( ) ), ReleaseIdentity.Feed );
    }
}
