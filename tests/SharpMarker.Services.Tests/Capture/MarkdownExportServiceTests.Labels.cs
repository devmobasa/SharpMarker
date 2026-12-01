using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed partial class MarkdownExportServiceTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public void ExportedPageHeadingsAndEscapedAltTextHaveEnglishAndChineseGoldens( bool chinese )
    {
        using var fixture = new ExportFixture( 3 );
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var pages = fixture.Request.Snapshot.Document.Scenes;
        var named = pages[0] with { Name = @"计划 [diagram] *bold* _note_ `code` <tag> &amp; ~del~ \ end ###" };
        var snapshot = fixture.Request.Snapshot with
        {
            Document = fixture.Request.Snapshot.Document with { Scenes = [named, .. pages.Skip( 1 )] }
        };

        var request = fixture.Request with
        {
            Snapshot = snapshot,
            Name = "Board *bold* &amp; ###",
            PageLabelFormat = text.CommandPanel.MarkdownExport[MarkdownExportTextKey.PageLabel]
        };

        var result = new MarkdownExportService( ).Save( request, fixture.Capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( result );
        var markdown = File.ReadAllText( file.Path );
        var parsed = CommonMarkChecks.Parse( markdown );
        var heading = Assert.Single( parsed.Elements( "h1" ) );
        Assert.Equal( request.Name, heading.Value );
        Assert.Empty( heading.Elements( ) );
        var headings = parsed.Elements( "h2" ).ToArray( );
        Assert.Equal( chinese ? "第 1 页: " + named.Name : "Page 1: " + named.Name, headings[0].Value );
        Assert.Empty( headings[0].Elements( ) );
        Assert.Equal( chinese ? "第 2 页" : "Page 2", headings[1].Value );
        Assert.Equal( chinese ? "第 3 页: 空白页" : "Page 3: 空白页", headings[2].Value );
        var images = parsed.Descendants( "img" ).ToArray( );
        Assert.Equal( headings.Select( item => item.Value ), images.Select( image => ( string? ) image.Attribute( "alt" ) ) );
        Assert.Equal( ["./page-01.png", "./page-02.png", "./page-03.png"], images.Select( image => ( string? ) image.Attribute( "src" ) ) );
        VerifyLabels( markdown, chinese );
        Assert.EndsWith( "\n", markdown );
        Assert.False( markdown.EndsWith( "\n\n", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public void TheLastPageEndsWithOneLineFeedWhetherItHasTextOrIsEmpty( bool empty )
    {
        using var fixture = new ExportFixture( 1 );
        var body = empty ? "" : fixture.Request.PageText[0];
        var page = fixture.Request.Snapshot.Document.Active;
        if ( empty )
        {
            page = page with { Shapes = [] };
        }

        var snapshot = fixture.Request.Snapshot with { Document = fixture.Request.Snapshot.Document with { Scenes = [page] } };
        var request = fixture.Request with { Snapshot = snapshot, PageText = [body] };
        var result = new MarkdownExportService( ).Save( request, fixture.Capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( result );
        var bytes = File.ReadAllBytes( file.Path );
        Assert.Equal( ( byte ) '\n', bytes[^1] );
        Assert.NotEqual( ( byte ) '\n', bytes[^2] );
        if ( !empty )
        {
            Assert.EndsWith( body, System.Text.Encoding.UTF8.GetString( bytes ) );
        }
    }

    private static void VerifyLabels( string markdown, bool chinese, [CallerFilePath] string source = "" )
    {
        var language = chinese ? "Chinese" : "English";
        var stem = Path.Combine( Path.GetDirectoryName( source )!, Path.GetFileNameWithoutExtension( source ) + "." + language );
        var path = stem + ".verified.json";
        var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var actual = JsonSerializer.Serialize( markdown, options ) + "\n";
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( stem + ".received.json", actual );
        }

        Assert.Equal( expected, actual );
    }
}
