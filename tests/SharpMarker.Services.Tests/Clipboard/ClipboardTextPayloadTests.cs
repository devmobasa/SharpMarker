using System.Runtime.Versioning;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ClipboardTextPayloadTests
{
    [Theory]
    [InlineData( "{\"kind\":\"wayscriber.shapes\"}", true )]
    [InlineData( " \r\n\t{\"kind\":\"wayscriber.shapes\"} \r\n", true )]
    [InlineData( "{\"data\":[{\"kind\":\"other\"}],\"kind\":\"wayscriber.shapes\"}", true )]
    [InlineData( "{\"k\\u0069nd\":\"wayscriber.\\u0073hapes\"}", true )]
    [InlineData( "{\"kind\":\"other\",\"kind\":\"wayscriber.shapes\"}", true )]
    [InlineData( "{\"kind\":\"wayscriber.shapes\",\"kind\":\"other\"}", false )]
    [InlineData( "{\"kind\":\"other\",\"data\":{\"kind\":\"wayscriber.shapes\"}}", false )]
    [InlineData( "[{\"kind\":\"wayscriber.shapes\"}]", false )]
    [InlineData( "{\"kind\":7}", false )]
    [InlineData( "{\"kind\":{\"kind\":\"wayscriber.shapes\"}}", false )]
    [InlineData( "{\"Kind\":\"wayscriber.shapes\"}", false )]
    [InlineData( "{\"kind\":\"wayscriber.shapes.extra\"}", false )]
    [InlineData( "{\"kind\":\"wayscriber.shapes\",}", false )]
    [InlineData( "{\"kind\":\"wayscriber.shapes\"} trailing", false )]
    [InlineData( "{\"kind\":\"wayscriber.shapes\"} {}", false )]
    [InlineData( "{\"kind\":\"wayscriber.shapes\",\"data\":[", false )]
    [InlineData( "{\"kind\":\"wayscriber.shapes\"/* comment */}", false )]
    public async Task TextReadsRecognizeOnlyTheStrictRootShapeEnvelope( string text, bool shapes )
    {
        using var reader = new StandInTool( "if [ \"$1\" = --list-types ]; then echo text/plain; else cat \"$0.value\"; fi\n" );
        File.WriteAllText( reader.Path + ".value", text );
        var clipboard = new ClipboardService( ManualTimeProvider.Still( ), reader: reader.Path );
        var editor = await clipboard.ReadTextAsync( TestContext.Current.CancellationToken );
        var canvas = await clipboard.ReadAsync( ["text/plain;charset=utf-8", "text/plain"], TestContext.Current.CancellationToken );
        if ( shapes )
        {
            Assert.Equal( ProcessFailure.Input, editor.Failure );
            Assert.Empty( editor.Output );
            Assert.Null( canvas );
        }
        else
        {
            Assert.True( editor.Success );
            Assert.Equal( text, editor.Text );
            Assert.NotNull( canvas );
            Assert.Equal( text, System.Text.Encoding.UTF8.GetString( canvas.Bytes ) );
        }
    }
}
