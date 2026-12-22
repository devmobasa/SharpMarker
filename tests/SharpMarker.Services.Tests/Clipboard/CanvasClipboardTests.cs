using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Domain;
using SharpMarker.Services.Clipboard;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class CanvasClipboardTests
{
    [Theory]
    [InlineData( "application/x-wayscriber-shapes", "image/png\nimage/jpeg\ntext/uri-list\ntext/plain;charset=utf-8\ntext/plain" )]
    [InlineData( "image/png", "image/jpeg\ntext/uri-list\ntext/plain;charset=utf-8\ntext/plain" )]
    [InlineData( "image/jpeg", "text/uri-list\ntext/plain;charset=utf-8\ntext/plain" )]
    [InlineData( "text/uri-list", "text/plain;charset=utf-8\ntext/plain" )]
    [InlineData( "text/plain;charset=utf-8", "text/plain" )]
    [InlineData( "text/plain", "" )]
    public async Task ClipboardPriorityKeepsEveryExistingTypeAheadOfText( string expected, string lowerPriority )
    {
        using var tool = Reader( );
        File.WriteAllText( tool.Path + ".types", lowerPriority + "\n" + expected );
        var scene = SceneId.New( );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 40, 20 ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle )
        };

        var source = new ShapeClipboardContent( Guid.NewGuid( ), 1, [shape], [] );

        var bytes = expected == "application/x-wayscriber-shapes"
            ? ShapeClipboardCodec.Encode( source, TestContext.Current.CancellationToken )
            : "literal text"u8.ToArray( );

        File.WriteAllBytes( tool.Path + ".value", bytes );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: tool.Path ) );
        var result = await channel.ReadAsync( TestContext.Current.CancellationToken );
        Assert.Null( result.Failure );
        Assert.Equal( ["--list-types", "--type " + expected + " --no-newline"], File.ReadAllLines( tool.Path + ".calls" ) );
        if ( expected == "application/x-wayscriber-shapes" )
        {
            Assert.Equal( source.Instance, result.Shapes!.Instance );
        }
        else
        {
            Assert.Equal( expected, result.Other!.Mime );
            Assert.Equal( bytes, result.Other.Bytes );
            if ( expected.StartsWith( "text/plain", StringComparison.Ordinal ) )
            {
                Assert.Equal( "literal text", ClipboardCanvasText.Decode( scene, result.Other.Bytes ).Text );
            }
        }
    }

    [Fact]
    public async Task PasteAsNotesRequestsTextEvenWhenImagesAndFileListsAreOffered( )
    {
        using var tool = Reader( );
        File.WriteAllText( tool.Path + ".types",
            "image/png\nimage/jpeg\ntext/uri-list\ntext/plain\ntext/plain;charset=utf-8" );
        File.WriteAllText( tool.Path + ".value", "- note" );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: tool.Path ) );
        var result = await channel.ReadAsync( TestContext.Current.CancellationToken, textOnly: true );
        Assert.Null( result.Shapes );
        Assert.Equal( "text/plain;charset=utf-8", result.Other!.Mime );
        Assert.Equal( "- note", ClipboardCanvasText.Decode( SceneId.New( ), result.Other.Bytes, true ).Text );
    }

    [Fact]
    public async Task EmptyTextIsDeliveredForTheOwnersEmptyNoticeAndMalformedUtf8IsRefused( )
    {
        using var tool = Reader( );
        File.WriteAllText( tool.Path + ".types", "text/plain" );
        File.WriteAllBytes( tool.Path + ".value", [] );
        var channel = new ShapeClipboardChannel( new( ManualTimeProvider.Still( ), reader: tool.Path ) );
        var result = await channel.ReadAsync( TestContext.Current.CancellationToken );
        Assert.NotNull( result.Other );
        Assert.Equal( "", ClipboardCanvasText.Decode( SceneId.New( ), result.Other.Bytes ).Text );
        Assert.Null( ClipboardCanvasText.Decode( SceneId.New( ), [0xc3, 0x28] ).Text );
        Assert.Equal( "中文 👩‍👧", ClipboardCanvasText.Decode( SceneId.New( ), Encoding.UTF8.GetBytes( "中文 👩‍👧" ) ).Text );
    }

    private static StandInTool Reader( ) => new( "echo \"$*\" >> \"$0.calls\"\n" +
        "if [ \"$1\" = --list-types ]; then cat \"$0.types\"; else cat \"$0.value\"; fi\n" );
}
