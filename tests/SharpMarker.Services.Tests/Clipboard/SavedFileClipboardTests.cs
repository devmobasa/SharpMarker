using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>A saved file goes on the clipboard as a reference to it, and only while nothing else was copied as it was being made.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class SavedFileClipboardTests
{
    /// <summary>The same contents whatever is asked, as a clipboard nobody touches.</summary>
    private const string Unchanged = "if [ \"$1\" = --list-types ]; then echo text/plain; else printf same; fi\n";

    /// <summary>New contents on every read, as a clipboard someone keeps copying to.</summary>
    private const string Changing =
        "n=$(cat \"$0.n\" 2>/dev/null || echo 0); echo $((n+1)) > \"$0.n\"\n" +
        "if [ \"$1\" = --list-types ]; then echo text/plain; else printf \"copy$n\"; fi\n";

    private const string Recorder = "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.bytes\"\n";

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TheReferenceIsAnEscapedFileAddressOnALineOfItsOwn( )
    {
        var list = SavedFileClipboard.UriList( "/home/user/Pictures/Whiteboard - Page 1.mp4" );

        Assert.Equal( "file:///home/user/Pictures/Whiteboard%20-%20Page%201.mp4\r\n", System.Text.Encoding.UTF8.GetString( list ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AnUntouchedClipboardTakesTheFile( )
    {
        using var reader = new StandInTool( Unchanged );
        using var writer = new StandInTool( Recorder );
        var files = new SavedFileClipboard( new ClipboardService( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ) );
        var stop = TestContext.Current.CancellationToken;

        var before = await files.BeforeAsync( stop );
        var result = await files.CopyAsync( "/tmp/replay.mp4", before, stop );

        Assert.Equal( ClipboardFileResult.Copied, result );
        Assert.Equal( "text/uri-list", File.ReadAllText( writer.Path + ".mime" ) );
        Assert.Equal( "file:///tmp/replay.mp4\r\n", File.ReadAllText( writer.Path + ".bytes" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AClipboardChangedMeanwhileIsLeftAlone( )
    {
        using var reader = new StandInTool( Changing );
        using var writer = new StandInTool( Recorder );
        var files = new SavedFileClipboard( new ClipboardService( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path ) );
        var stop = TestContext.Current.CancellationToken;

        var before = await files.BeforeAsync( stop );
        var result = await files.CopyAsync( "/tmp/replay.mp4", before, stop );

        Assert.Equal( ClipboardFileResult.LeftAlone, result );
        Assert.False( File.Exists( writer.Path + ".bytes" ) );
    }

    [Fact]
    public async Task AWriterThatFailsSaysSo( )
    {
        var runner = new SavedFileRunner( );
        var files = new SavedFileClipboard( new ClipboardService( ManualTimeProvider.Still( ), runner ) );
        var stop = TestContext.Current.CancellationToken;
        var before = await files.BeforeAsync( stop );

        Assert.NotNull( before );
        Assert.Equal( ClipboardFileResult.Failed, await files.CopyAsync( "/tmp/replay.mp4", before, stop ) );
        Assert.Equal( 1, runner.Writes );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    public async Task AFailedFingerprintReadLeavesTheClipboardAlone( int failedRead )
    {
        var runner = new SavedFileRunner( failedRead );
        var files = new SavedFileClipboard( new ClipboardService( ManualTimeProvider.Still( ), runner ) );
        var stop = TestContext.Current.CancellationToken;
        var before = await files.BeforeAsync( stop );

        Assert.Equal( ClipboardFileResult.LeftAlone, await files.CopyAsync( "/tmp/replay.mp4", before, stop ) );
        Assert.Equal( 0, runner.Writes );
    }

    private sealed class SavedFileRunner( int failedRead = 0 ) : IProcessRunner
    {
        private int _reads;

        public int Writes { get; private set; }

        public Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
            CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
            IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
        {
            cancellationToken.ThrowIfCancellationRequested( );
            if ( executable == "setsid" )
            {
                Writes++;

                return Task.FromResult( new ProcessResult( 1, [], "writer failed" ) );
            }

            _reads++;
            if ( _reads == failedRead )
            {
                return Task.FromResult( new ProcessResult( -1, [], "reader timed out", ProcessFailure.Timeout ) );
            }

            var output = arguments[0] == "--list-types" ? "text/plain\n"u8.ToArray( ) : "same"u8.ToArray( );

            return Task.FromResult( new ProcessResult( 0, output, string.Empty ) );
        }
    }
}
