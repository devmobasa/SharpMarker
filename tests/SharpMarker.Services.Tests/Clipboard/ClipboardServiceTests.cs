using SharpMarker.Services.Clipboard;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ClipboardServiceTests
{
    [Theory]
    [InlineData( "text", "text/plain;charset=utf-8" )]
    [InlineData( "jpg", "image/jpeg" )]
    [InlineData( ".png", "image/png" )]
    [Trait( "Category", "Linux" )]
    public async Task WriterTransmitsExactBytesWithTheDeclaredMime( string format, string mime )
    {
        using var tool = new StandInTool( "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.bytes\"\n" );
        var service = new ClipboardService( ManualTimeProvider.Still( ), writer: tool.Path );
        var result = await service.WriteAsync( "payload"u8.ToArray( ), format, TestContext.Current.CancellationToken );

        Assert.True( result.Success );
        Assert.Equal( mime, File.ReadAllText( tool.Path + ".mime" ) );
        Assert.Equal( "payload", File.ReadAllText( tool.Path + ".bytes" ) );
    }

    [Theory]
    [InlineData( 8 )]
    [InlineData( 1024 )]
    [Trait( "Category", "Linux" )]
    public async Task TextCopySupportsUsefulTextAndStartsTheOwnerInItsOwnSession( int characters )
    {
        using var tool = new StandInTool( "ps -o pid=,sid= -p $$ > \"$0.session\"\ncat > \"$0.bytes\"\n" );
        var bytes = System.Text.Encoding.UTF8.GetBytes( new string( 'é', characters ) );
        var service = new ClipboardService( ManualTimeProvider.Still( ), writer: tool.Path );
        var result = await service.WriteAsync( bytes, "text", TestContext.Current.CancellationToken );
        Assert.True( result.Success );
        Assert.Equal( bytes, File.ReadAllBytes( tool.Path + ".bytes" ) );
        var identity = File
            .ReadAllText( tool.Path + ".session" )
            .Split( ( char[]? ) null, StringSplitOptions.RemoveEmptyEntries );

        Assert.Equal( identity[0], identity[1] );
    }

    [Fact]
    public async Task TextCopyRefusesMoreThanOneMiBBeforeStartingATool( )
    {
        using var tool = new StandInTool( "touch \"$0.started\"\ncat > /dev/null\n" );
        var service = new ClipboardService( ManualTimeProvider.Still( ), writer: tool.Path );
        var result = await service.WriteAsync( new byte[1024 * 1024 + 1], "text", TestContext.Current.CancellationToken );

        Assert.False( result.Success );
        Assert.False( File.Exists( tool.Path + ".started" ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task NegotiationAndPayloadShareOneFiveSecondBudget( )
    {
        using var tool = new StandInTool( "sleep 3\nif [ \"$1\" = --list-types ]; then echo image/png; else printf png; fi\n" );
        var service = new ClipboardService( TimeProvider.System, reader: tool.Path );
        var result = await service.ReadAsync( ["image/png"], TestContext.Current.CancellationToken );

        Assert.Null( result );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ReaderNegotiatesThenReadsOnePreferredMime( )
    {
        using var tool = new StandInTool( "echo \"$*\" >> \"$0.calls\"\n" +
                                          "if [ \"$1\" = --list-types ]; then printf 'image/jpeg\\nimage/png\\n'; else printf png; fi\n" );

        var service = new ClipboardService( ManualTimeProvider.Still( ), reader: tool.Path );
        var result = await service.ReadAsync( ["image/png", "image/jpeg"], TestContext.Current.CancellationToken );

        Assert.NotNull( result );
        Assert.Equal( "image/png", result.Mime );
        Assert.Equal( "png"u8.ToArray( ), result.Bytes );
        Assert.Equal( ["--list-types", "--type image/png --no-newline"], File.ReadAllLines( tool.Path + ".calls" ) );
    }

    [Theory]
    [InlineData( "printf '#123456'", "#123456" )]
    [InlineData( "printf ''", "" )]
    [Trait( "Category", "Linux" )]
    public async Task ColorReadPreservesACompleteTextOrAnEmptyClipboard( string command, string expected )
    {
        using var tool = new StandInTool( command + "\n" );
        var result = await new ClipboardService( ManualTimeProvider.Still( ), reader: tool.Path ).ReadColorAsync( TestContext.Current.CancellationToken );

        Assert.True( result.Success );
        Assert.Equal( expected, result.Text );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ColorReadStopsAt256Bytes( )
    {
        using var tool = new StandInTool( "exec cat /dev/zero\n" );
        var result = await new ClipboardService( ManualTimeProvider.Still( ), reader: tool.Path ).ReadColorAsync( TestContext.Current.CancellationToken );

        Assert.Equal( SharpMarker.Services.Processes.ProcessFailure.OutputLimit, result.Failure );
        Assert.Equal( 256, result.Output.Length );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ColorReadHasATwoSecondDeadline( )
    {
        using var tool = new StandInTool( "exec sleep 60\n" );
        var result = await new ClipboardService( TimeProvider.System, reader: tool.Path ).ReadColorAsync( TestContext.Current.CancellationToken );

        Assert.Equal( SharpMarker.Services.Processes.ProcessFailure.Timeout, result.Failure );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task PngReadKillsAProducerAt32MiB( )
    {
        using var tool = new StandInTool( "if [ \"$1\" = --list-types ]; then echo image/png; else exec cat /dev/zero; fi\n" );
        var service = new ClipboardService( ManualTimeProvider.Still( ), reader: tool.Path );
        var result = await service.ReadAsync( ["image/png"], TestContext.Current.CancellationToken );

        Assert.Null( result );
    }
}
