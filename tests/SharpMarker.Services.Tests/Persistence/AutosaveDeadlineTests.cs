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
}
