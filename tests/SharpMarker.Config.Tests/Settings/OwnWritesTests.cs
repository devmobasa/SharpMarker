using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>
/// The own-write ledger that the style library and the configuration share: a queued write is recognised by what it writes until it is
/// released, a written version afterwards, a read that is neither is external, and a write that failed leaves nothing behind.
/// </summary>
public sealed class OwnWritesTests
{
    private const int Capacity = 3;

    [Fact]
    public void AQueuedWriteIsRecognisedByWhatItWritesUntilItIsReleased( )
    {
        var writes = new OwnWrites<string>( Capacity ).Queue( "red", out var token );

        Assert.Equal( 1, token );
        writes.TakeQueued( content => content == "red", out var seen );
        Assert.True( seen );

        writes = writes.Release( token );
        writes.TakeQueued( content => content == "red", out var released );
        Assert.False( released );
    }

    /// <summary>
    /// The watcher reads a write before its save returns: the read is taken as that write, and it retires the writes queued before it, which
    /// the file has moved past, but not the ones queued after.
    /// </summary>
    [Fact]
    public void AWriteSeenEarlyRetiresTheWritesQueuedBeforeIt( )
    {
        var writes = new OwnWrites<string>( Capacity )
            .Queue( "red", out _ )
            .Queue( "green", out _ )
            .Queue( "blue", out _ );

        writes = writes.TakeQueued( content => content == "green", out var seen );

        Assert.True( seen );
        writes.TakeQueued( content => content == "red", out var older );
        Assert.False( older );
        writes.TakeQueued( content => content == "blue", out var newer );
        Assert.True( newer );
    }

    [Fact]
    public void AReadOfNeitherAQueuedWriteNorAWrittenVersionIsExternal( )
    {
        var writes = new OwnWrites<string>( Capacity )
            .Queue( "red", out _ )
            .Wrote( Version( "own" ) );

        writes.TakeQueued( content => content == "edited elsewhere", out var queued );

        Assert.False( queued );
        Assert.False( writes.IsWritten( Version( "edited elsewhere" ) ) );
        Assert.False( writes.IsWritten( null ) );
        Assert.True( writes.IsWritten( Version( "own" ) ) );
    }

    /// <summary>A write that failed leaves no version, and its release forgets what it would have written.</summary>
    [Fact]
    public void AFailedWriteLeavesNothingBehind( )
    {
        var writes = new OwnWrites<string>( Capacity ).Queue( "red", out var token );

        writes = writes
            .Wrote( null )
            .Release( token );

        writes.TakeQueued( content => content == "red", out var queued );
        Assert.False( queued );
        Assert.False( writes.IsWritten( Version( "red" ) ) );
    }

    /// <summary>A late read of an own write still counts as own while it is among the newest remembered; an older one counts as external.</summary>
    [Fact]
    public void OnlyTheNewestWrittenVersionsAreRemembered( )
    {
        var writes = new OwnWrites<string>( Capacity );
        for ( var index = 0; index <= Capacity; index++ )
        {
            writes = writes.Wrote( Version( index.ToString( System.Globalization.CultureInfo.InvariantCulture ) ) );
        }

        Assert.False( writes.IsWritten( Version( "0" ) ) );
        Assert.True( writes.IsWritten( Version( "1" ) ) );
        Assert.True( writes.IsWritten( Version( Capacity.ToString( System.Globalization.CultureInfo.InvariantCulture ) ) ) );
    }

    private static SettingsVersion Version( string fingerprint ) => new( "styles.json", fingerprint );
}
