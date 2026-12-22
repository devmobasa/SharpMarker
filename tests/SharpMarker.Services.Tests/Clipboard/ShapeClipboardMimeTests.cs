using System.Runtime.Versioning;
using SharpMarker.Domain;
using SharpMarker.Services.Clipboard;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ShapeClipboardMimeTests
{
    [Fact]
    public async Task CopyWritesAnExactShapeTypeThatWlClipboardDoesNotOfferAsText( )
    {
        using var writer = new StandInTool( "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.bytes\"\n" );
        using var reader = new StandInTool( "exit 1\n" );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), writer: writer.Path, reader: reader.Path ) );
        Assert.True( await channel.CopyAsync( Selection( ), TestContext.Current.CancellationToken ) );
        var mime = File.ReadAllText( writer.Path + ".mime" );
        Assert.False( IsWlClipboardText( mime ), "wl-copy would also offer the shape bytes as plain text." );
        Assert.Equal( "application/x-wayscriber-shapes", mime );
        Assert.NotNull( ShapeClipboardCodec.Decode( File.ReadAllBytes( writer.Path + ".bytes" ), TestContext.Current.CancellationToken ).Value );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task NewShapeTypeRestoresPublishedShapesWithOrWithoutTheLocalCopy( bool sameInstance )
    {
        using var writer = new StandInTool( "cat > \"$0.bytes\"\n" );
        using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo application/x-wayscriber-shapes; " +
                                            "else cat \"$0.value\"; fi\n" );
        var clipboard = new ClipboardService( ManualTimeProvider.Still( ), reader: reader.Path, writer: writer.Path );
        var sender = new ShapeClipboardChannel( clipboard );
        var source = Selection( );
        Assert.True( await sender.CopyAsync( source, TestContext.Current.CancellationToken ) );
        File.WriteAllBytes( reader.Path + ".value", File.ReadAllBytes( writer.Path + ".bytes" ) );
        var receiver = sameInstance ? sender : new ShapeClipboardChannel( clipboard );
        var read = await receiver.ReadAsync( TestContext.Current.CancellationToken );
        Assert.Null( read.Failure );
        Assert.NotNull( read.Shapes );
        Assert.Equal( source.Instance, read.Shapes.Instance );
        Assert.Equal( source.Shapes, read.Shapes.Shapes );
        if ( sameInstance )
        {
            Assert.Same( source, read.Shapes );
        }
    }

    // Mirrors wl-clipboard 2.3.0 src/util/string.c mime_type_is_text, without starting the real clipboard tools.
    private static bool IsWlClipboardText( string mime ) =>
        mime.StartsWith( "text/", StringComparison.Ordinal ) ||
        mime.Contains( "json", StringComparison.Ordinal ) ||
        mime.EndsWith( "script", StringComparison.Ordinal ) ||
        mime.EndsWith( "xml", StringComparison.Ordinal ) ||
        mime.EndsWith( "yaml", StringComparison.Ordinal ) ||
        mime.EndsWith( "csv", StringComparison.Ordinal ) ||
        mime.EndsWith( "ini", StringComparison.Ordinal ) ||
        mime.EndsWith( "pgp-keys", StringComparison.Ordinal );

    private static ShapeClipboardContent Selection( ) => new( Guid.NewGuid( ), 1, [
        new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle ),
            Size = new( 50, 40 )
        }
    ], [] );
}
