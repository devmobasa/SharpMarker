using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class AutosaveDeadlineTests
{
    [Theory]
    [InlineData( 1000, 500, -1, 1500 )]
    [InlineData( 9500, 100, -1, 500 )]
    [InlineData( 10000, 100, 2000, 3000 )]
    [InlineData( 11000, 100, 6000, 0 )]
    public void TakesTheFirstSaveDeadlineAndHonorsFailureBackoff( int unsaved, int idle, int failed, int expected )
    {
        var config = new SessionConfig { AutosaveSeconds = 10, AutosaveIdleMs = 2000, AutosaveFailureBackoffMs = 5000 };
        var failure = failed < 0 ? ( TimeSpan? ) null : TimeSpan.FromMilliseconds( failed );
        Assert.Equal( TimeSpan.FromMilliseconds( expected ),
            AutosaveDeadline.Next( config, TimeSpan.FromMilliseconds( unsaved ), TimeSpan.FromMilliseconds( idle ), failure ) );
    }

    [Theory]
    [InlineData( 5000, 0, 5 )]
    [InlineData( 5000, 1, 5 )]
    [InlineData( 5000, 2, 10 )]
    [InlineData( 5000, 3, 20 )]
    [InlineData( 5000, 6, 160 )]
    [InlineData( 5000, 7, 300 )]
    [InlineData( 5000, int.MaxValue, 300 )]
    [InlineData( 600_000, 1, 600 )]
    [InlineData( 600_000, 4, 600 )]
    public void EachFailureInARowDoublesTheRetryWaitUpToFiveMinutesOrALongerSetting( int firstMilliseconds, int failures, int expectedSeconds )
    {
        var config = new SessionConfig { AutosaveSeconds = 10, AutosaveIdleMs = 2000, AutosaveFailureBackoffMs = firstMilliseconds };
        var longUnsaved = TimeSpan.FromHours( 1 );

        var wait = AutosaveDeadline.Next( config, longUnsaved, longUnsaved, TimeSpan.Zero, failures );

        Assert.Equal( TimeSpan.FromSeconds( expectedSeconds ), wait );
    }
}
