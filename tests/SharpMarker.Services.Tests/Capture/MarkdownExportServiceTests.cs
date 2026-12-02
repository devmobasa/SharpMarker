using System.Collections.Immutable;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed partial class MarkdownExportServiceTests
{
    private static readonly Viewport Screen = new( new( 320, 240 ) );

    [Theory]
    [InlineData( 1 )]
    [InlineData( 3 )]
    [Trait( "Category", "Linux" )]
    public void FolderContainsEveryPageIncludingUnnamedAndEmptyWithRelativeLinksAndTheUnchangedCopyBody( int count )
    {
        using var fixture = new ExportFixture( count );
        var result = fixture.Save( stop: TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( result );
        Assert.Equal( Path.Combine( fixture.Root, "计划 & notes #1", "board.md" ), file.Path );
        var folder = Path.GetDirectoryName( file.Path )!;
        Assert.Equal( count + 1, Directory.GetFiles( folder ).Length );
        var bytes = File.ReadAllBytes( file.Path );
        Assert.False( bytes.AsSpan( ).StartsWith( Encoding.UTF8.Preamble ) );
        var markdown = Encoding.UTF8.GetString( bytes );
        Assert.StartsWith( "# 计划 \\& notes \\#1\n\n## Page 1: 开始 / Intro \\#1\n\n![Page 1: 开始 / Intro #1](./page-01.png)\n\n", markdown );
        using var text = new SkiaTextLayoutEngine( );
        var context = new ShapeContext( text, _ => null );
        var kinds = KindCatalog.Create( );
        for ( var index = 0; index < count; index++ )
        {
            var filename = $"page-{index + 1:D2}.png";
            var baseUri = new Uri( file.Path );
            var link = new Uri( baseUri, "./" + Uri.EscapeDataString( filename ) );
            Assert.Equal( Path.Combine( folder, filename ), link.LocalPath );
            Assert.Contains( "%20&%20notes%20%231", link.AbsoluteUri );
            Assert.Contains( "%E8%AE%A1%E5%88%92", link.AbsoluteUri );
            Assert.True( File.Exists( link.LocalPath ) );
            var page = fixture.Request.Snapshot.Document.Scenes[index];
            var body = PageMarkdown.Format( page, kinds, context, includeHeading: false ).Text;
            Assert.Contains( $"(./{filename})\n", markdown );
            if ( body.Length > 0 )
            {
                Assert.Contains( $"(./{filename})\n\n" + body, markdown );
            }

            var copied = PageMarkdown.Format( page, kinds, context ).Text;
            if ( !string.IsNullOrWhiteSpace( page.Name ) && body.Length > 0 )
            {
                Assert.Equal( "## 开始 / Intro \\#1\n\n" + body, copied );
            }
            else
            {
                Assert.Equal( body, copied );
            }
        }

        Assert.Contains( "1. 第一步  \n   继续\n", markdown );
        if ( count > 1 )
        {
            Assert.Contains( "## Page 2\n\n![Page 2](./page-02.png)\n\n## Page 3: 空白页\n", markdown );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ExistingFolderAndFileGetSuffixesAndKeepTheirContents( )
    {
        using var fixture = new ExportFixture( 1 );
        var first = fixture.Save( stop: TestContext.Current.CancellationToken );
        var firstFile = Assert.IsType<CaptureFileResult.Published>( first );
        var original = File.ReadAllBytes( firstFile.Path );
        File.WriteAllText( Path.Combine( fixture.Root, fixture.Request.Name + "_1" ), "keep" );
        var next = fixture.Save( stop: TestContext.Current.CancellationToken );
        var nextFile = Assert.IsType<CaptureFileResult.Published>( next );
        Assert.Equal( Path.Combine( fixture.Root, fixture.Request.Name + "_2", "board.md" ), nextFile.Path );
        Assert.Equal( original, File.ReadAllBytes( firstFile.Path ) );
        Assert.Equal( "keep", File.ReadAllText( Path.Combine( fixture.Root, fixture.Request.Name + "_1" ) ) );
    }

    [Theory]
    [InlineData( ".markdown.tmp-my-kept-export" )]
    [InlineData( ".markdown.tmp-0123456789abcdef0123456789abcdef" )]
    [Trait( "Category", "Linux" )]
    public void ALaterCaptureKeepsPublishedMarkdownFoldersEvenWithAnExactTemporaryName( string template )
    {
        using var fixture = new ExportFixture( 1 );
        var capture = fixture.Capture with { PdfFilenameTemplate = template };
        var first = new MarkdownExportService( ).Save( fixture.Request, capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( first );

        var document = file.Path;
        var folder = Path.GetDirectoryName( document )!;
        var markdown = File.ReadAllBytes( document );
        var picture = File.ReadAllBytes( Path.Combine( folder, "page-01.png" ) );
        Directory.SetLastWriteTimeUtc( folder, DateTimeOffset.UnixEpoch.UtcDateTime - TimeSpan.FromDays( 2 ) );

        var next = new CaptureFileSaver( ).Save( fixture.Root, "shot", new( "Board" ), "png", [1, 2], DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );

        Assert.IsType<CaptureFileResult.Published>( next );
        Assert.True( Directory.Exists( folder ) );
        Assert.Equal( markdown, File.ReadAllBytes( document ) );
        Assert.Equal( picture, File.ReadAllBytes( Path.Combine( folder, "page-01.png" ) ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AnEntirelyEmptySinglePageStillGetsItsHeadingAndPicture( )
    {
        using var fixture = new ExportFixture( 1 );
        var page = fixture.Request.Snapshot.Document.Active with { Name = "", Shapes = [] };
        var session = fixture.Request.Snapshot with { Document = fixture.Request.Snapshot.Document with { Scenes = [page] } };
        var request = fixture.Request with { Snapshot = session, PageText = [""] };
        var result = new MarkdownExportService( ).Save( request, fixture.Capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( result );
        Assert.Equal( "# 计划 \\& notes \\#1\n\n## Page 1\n\n![Page 1](./page-01.png)\n", File.ReadAllText( file.Path ) );
        Assert.Equal( 2, Directory.GetFiles( Path.GetDirectoryName( file.Path )! ).Length );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void FolderUsesTheConfiguredPdfTemplateAndBoardWidePlaceholders( )
    {
        using var fixture = new ExportFixture( 1 );
        var request = fixture.Request with { Name = "计划 / A & B" };
        var capture = fixture.Capture with { PdfFilenameTemplate = "{scene}-{board}-{page}-%Y%m%d_%H%M%S" };
        var result = new MarkdownExportService( ).Save( request, capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( result );
        Assert.Equal( Path.Combine( fixture.Root, "计划 _ A & B-计划 _ A & B-all pages-19700101_000000", "board.md" ), file.Path );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void PicturesUseThePdfPaperOrientationFitMarginsAndPageBackground( )
    {
        using var fixture = new ExportFixture( 1 );
        var snapshot = fixture.Request.Snapshot;
        var session = snapshot.WithPageOnSolidBoard( snapshot.Document.Active, new( 30, 100, 170 ) );
        var request = fixture.Request with { Snapshot = session };
        var options = new PdfConfig
        {
            PageSize = PdfPageSize.Custom,
            CustomWidth = 200,
            CustomHeight = 300,
            Orientation = PdfOrientation.Landscape,
            Fit = PdfFit.FitViewportToPage,
            PageMargin = 20,
            Labels = true
        };

        var result = new MarkdownExportService( ).Save( request, fixture.Capture, options, 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken );
        var file = Assert.IsType<CaptureFileResult.Published>( result );
        using var picture = SkiaSharp.SKBitmap.Decode( Path.Combine( Path.GetDirectoryName( file.Path )!, "page-01.png" ) );
        Assert.Equal( (300, 200), (picture.Width, picture.Height) );
        Assert.Equal( 0, picture.GetPixel( 0, 0 ).Alpha );
        Assert.Equal( new SkiaSharp.SKColor( 30, 100, 170 ), picture.GetPixel( 50, 50 ) );
        var pdf = PdfExportService.Prepare( session, request.Pages, request.Name, 1, _ => null, DateTimeOffset.UnixEpoch,
            TestContext.Current.CancellationToken, options: options );
        var bytes = Assert.IsType<byte[]>( pdf.Value );
        Assert.Contains( "/MediaBox [0 0 300 200]", Encoding.Latin1.GetString( bytes ) );
    }

    private sealed class ExportFixture : IDisposable
    {
        internal string Root { get; } = Directory.CreateTempSubdirectory( "sm-markdown 空格 & #-" ).FullName;

        internal SaveBoardMarkdown Request { get; }

        internal CaptureConfig Capture => new( ) { ScreenshotDirectory = Root, PdfFilenameTemplate = "{board}" };

        internal ExportFixture( int count )
        {
            var session = Session.Create( );
            var scene = session.Document.Active;
            var text = new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 80, 60 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Text ),
                Text = "第一步\n继续",
                TextStyle = new( "Sans", 16 )
            };

            var callout = new CalloutShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 30, 60 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Callout ),
                Number = 1,
                Radius = 12
            };

            var arrow = new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = callout.Placement,
                Style = session.Tools.StyleFor( Tool.Arrow ),
                End = new( 50, 0 ),
                StartAttachment = callout.Id,
                EndAttachment = text.Id
            };

            var pages = new List<Scene> { scene with { Name = "开始 / Intro #1", Shapes = [text, callout, arrow] } };
            for ( var index = 1; index < count; index++ )
            {
                pages.Add( Scene.Create( index == 1 ? "" : "空白页" ) with { Board = scene.Board } );
            }

            session = session with { Document = session.Document with { Scenes = [.. pages] } };
            using var layout = new SkiaTextLayoutEngine( );
            var context = new ShapeContext( layout, _ => null );
            var bodies = pages.Select( page => PageMarkdown.Format( page, KindCatalog.Create( ), context, includeHeading: false ).Text );
            Request = new( default, session, [.. pages.Select( page => new PdfScene( page.Id, Screen ) )], [.. bodies], "计划 & notes #1" )
            {
                PageLabelFormat = UiText.English.CommandPanel.MarkdownExport[MarkdownExportTextKey.PageLabel]
            };
        }

        internal CaptureFileResult Save( MarkdownExportService? service = null, CancellationToken stop = default, Action<int, int>? progress = null,
            PdfConfig? options = null ) =>
            (service ?? new( )).Save( Request, Capture, options ?? new( ), 1, _ => null, DateTimeOffset.UnixEpoch, stop, progress: progress );

        public void Dispose( ) => Directory.Delete( Root, recursive: true );
    }
}
