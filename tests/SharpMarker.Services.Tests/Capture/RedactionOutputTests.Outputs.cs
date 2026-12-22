using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>Each output of the redacted page, made over one version of what lies beneath it.</summary>
public sealed partial class RedactionOutputTests
{
    private const string Question = "Which button?";

    private const string Title = "Redacted";

    private const int BytesPerPixel = 4;

    private const int ReplayStepMilliseconds = 200;

    private static readonly ReplayFileOptions ReplayOptions = new( 0, 0, ReplaySize.Automatic, ReplayLivePage.White );

    private static readonly DateTimeOffset BundleNow = new( 2026, 12, 1, 12, 0, 0, TimeSpan.Zero );

    private static readonly ExportPlan Plan = new( RedactedPage.Width, RedactedPage.Height, 1, null, null );

    /// <summary>The region a capture or recognition picks: most of the page, across both redactions.</summary>
    private static readonly Rect2 Region = new( 20, 20, 380, 280 );

    private static readonly Point2 Centre = new( RedactedPage.Width / 2f, RedactedPage.Height / 2f );

    /// <summary>A desktop pixel under the rectangle redaction at a scale from 1.5 to 2.</summary>
    private static readonly (int X, int Y) UnderRectangle = (165, 135);

    /// <summary>The page over the frozen desktop at 100%.</summary>
    private static Viewport Desktop( ) => new( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( RedactedPage.Picture, true ) };

    private static Func<AssetId, ReadOnlyMemory<byte>?> Assets( RedactedContent page ) => asset => page.Asset( asset );

    private static RasterPixels Pixels( byte[] png )
    {
        var pixels = CapturePixels.Decode( png );
        if ( pixels is null )
        {
            throw new ArgumentException( "The pattern did not decode", nameof( png ) );
        }

        return pixels.Value;
    }

    private static byte[] ScreenshotPng( RedactedContent page )
    {
        var pixels = Pixels( page.Png );
        var session = Page( page );
        var result = AnnotatedDesktopCapture.Compose( new( pixels, true, null ), pixels, session, session.Document.Active, Desktop( ), Assets( page ), true,
            page.Colors.OverScreen( Desktop( ) ), TestContext.Current.CancellationToken );

        return CapturePixels.Png( result.Pixels!.Value )!;
    }

    private static byte[] RegionCapturePng( RedactedContent page )
    {
        var image = RegionReviewPreparation.Prepare( Pixels( page.Png ), Page( page ), Desktop( ), Region, Assets( page ), true,
            TestContext.Current.CancellationToken, colors: page.Colors.OverScreen( Desktop( ) ) );

        return image.Region!.Drawings!.Png.ToArray( );
    }

    private static async Task<byte[]> ExportPngAsync( RedactedContent page )
    {
        var scene = Page( page ).Document.Active;
        var prepared = await new ExportPreparationService( ).PrepareAsync( scene, Backdrop.Live, Desktop( ), Plan,
            Metadata( page ), Assets( page ), true, TestContext.Current.CancellationToken, colors: page.Colors.OverScreen( Desktop( ) ) );

        return Assert
            .IsType<ReviewImage>( prepared.Value )
            .Png.ToArray( );
    }

    /// <summary>The sanitized copy of a page whose picture lies beneath its redactions.</summary>
    private static byte[] SanitizedCopyPng( RedactedContent page )
    {
        var copy = SanitizedCopyService.Prepare( PicturePage( page ), new( RedactedPage.Width, RedactedPage.Height ), Assets( page ),
            TestContext.Current.CancellationToken );

        return Assert
            .Single( copy.Assets )
            .Value;
    }

    /// <summary>
    /// A copied selection of a picture and the redactions over it, in a box around them all. The box gives the selection a width and height in
    /// whole pixels: some fractional ones have no scale that rounds to both, and are refused.
    /// </summary>
    private static byte[] SelectionPng( RedactedContent page )
    {
        var picture = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = RedactedPage.Picture,
            Size = new( RedactedPage.Width, RedactedPage.Height ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Image )
        };

        var frame = RedactedShapes.Box( new( -100, -100 ), new( 700, 500 ), RedactedShapes.Light );

        return SelectionImageExporter.Render( [frame, picture, .. page.Shapes], Metadata( page ), Assets( page ), 1,
            stop: TestContext.Current.CancellationToken, colors: page.Colors );
    }

    /// <summary>The marked image of a capture bundle: the desktop with the page's marks.</summary>
    private static byte[] BundlePng( RedactedContent page ) => BundleFile( page, "image.png" );

    /// <summary>A file of the capture bundle that answers a question about the page.</summary>
    private static byte[] BundleFile( RedactedContent page, string name )
    {
        var captures = Directory.CreateTempSubdirectory( "sharp-redaction-bundle-" );
        try
        {
            var bundle = new CaptureBundleWriter( BundleNow ).Save( Path.Combine( captures.FullName, "screenshots" ), Question,
                Pixels( page.Png ), Page( page ), new( new( RedactedPage.Width, RedactedPage.Height ) ), Region, Assets( page ), UiText.English.Capture,
                TestContext.Current.CancellationToken, colors: page.Colors );

            return File.ReadAllBytes( Path.Combine( Path.GetDirectoryName( bundle.Image )!, name ) );
        }
        finally
        {
            captures.Delete( true );
        }
    }

    /// <summary>The image of a problem report taken over the frozen desktop: the desktop under the page's marks, its redactions secured.</summary>
    private static byte[] ProblemReportPng( RedactedContent page )
    {
        var reports = Directory.CreateTempSubdirectory( "sharp-redaction-report-" );
        try
        {
            var details = new CaptureReportDetails( Question, Question );
            var bundle = new CaptureBundleWriter( BundleNow ).Save( reports.FullName, Question, Pixels( page.Png ), Page( page ), Desktop( ), null,
                Assets( page ), UiText.English.Capture, TestContext.Current.CancellationToken, colors: page.Colors, diagnostics: details,
                directoryResolved: true );

            return File.ReadAllBytes( bundle.Image );
        }
        finally
        {
            reports.Delete( true );
        }
    }

    /// <summary>The frames that a replay of the picture page hands to the encoder: before everything on it was moved, and after.</summary>
    private static byte[] ReplayFrames( RedactedContent page )
    {
        var session = PicturePage( page );
        var after = session.Document.Active;
        var before = after with { Shapes = RedactedStacks.BeforeMove( after.Shapes ) };
        var frames = Interaction.Runtime.Core.ReplayFrames.Covered( [before, after], KindCatalog.Create( ), new( new TestTextLayout( ), _ => null ) );
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) );
        var request = new SaveReplay( new( 1 ), session, after.Id, frames, view, ReplayFormat.Mp4, [ReplayStepMilliseconds], ReplayOptions, Title, Title,
            Title );

        var plan = ReplayPlan.For( view.Size, request.StepMilliseconds, request.Format, request.Options );
        using var written = new MemoryStream( );
        ReplayExportService.WriteFrames( written, request, plan, Assets( page ), page.Colors, null, TestContext.Current.CancellationToken );

        return written.ToArray( );
    }

    /// <summary>What a Markdown export of the page writes: its document, or the picture of the page beside it.</summary>
    private static byte[] MarkdownFile( RedactedContent page, bool document )
    {
        var exports = Directory.CreateTempSubdirectory( "sharp-redaction-markdown-" );
        try
        {
            var session = PicturePage( page );
            var pages = ImmutableArray.Create( new PdfScene( session.Document.Active.Id, new( new( RedactedPage.Width, RedactedPage.Height ) ) ) );
            var layout = new ShapeContext( new TestTextLayout( ), _ => null );
            var text = PageMarkdown.Format( session.Document.Active, KindCatalog.Create( ), layout, includeHeading: false,
                hiddenText: UiText.English.Capture.HiddenText );

            var label = UiText.English.CommandPanel.MarkdownExport[MarkdownExportTextKey.PageLabel];
            var request = new SaveBoardMarkdown( new( 1 ), session, pages, [text.Text], Title ) { PageLabelFormat = label };
            var capture = new CaptureConfig { ScreenshotDirectory = exports.FullName, PdfFilenameTemplate = Title };

            var saved = new MarkdownExportService( ).Save( request, capture, new( ), 1, Assets( page ), BundleNow, TestContext.Current.CancellationToken,
                page.Colors );

            var path = Assert.IsType<CaptureFileResult.Published>( saved ).Path;

            return File.ReadAllBytes( document ? path : Path.Combine( Path.GetDirectoryName( path )!, "page-01.png" ) );
        }
        finally
        {
            exports.Delete( true );
        }
    }

    /// <summary>What copy text from screen hands to the recognizer for the page.</summary>
    private static byte[] RecognizedPng( RedactedContent page ) =>
        new ScreenTextSource( Page( page ), Desktop( ), RedactedPage.Picture )
            .Covered( page.Png, TestContext.Current.CancellationToken )
            .ToArray( );

    /// <summary>The same for a frozen desktop held as pixels, as the Windows preview holds it.</summary>
    private static byte[] RecognizedPixels( RedactedContent page )
    {
        var source = new ScreenTextSource( Page( page ), Desktop( ), RedactedPage.Picture );

        var covered = source.Covered( Pixels( page.Png ), TestContext.Current.CancellationToken );

        return Assert
            .NotNull( covered )
            .Bgra.ToArray( );
    }

    /// <summary>What recognition reads of the secured page over one version of what lies beneath, picked in <paramref name="view"/>.</summary>
    private static byte[] Recognized( Beneath beneath, Viewport view ) =>
        new ScreenTextSource( Page( RedactedPage.Content( RedactionMode.Secure, RedactedMarks.None, beneath ) ), view, RedactedPage.Picture )
            .Covered( RedactedPage.Png( beneath ), TestContext.Current.CancellationToken )
            .ToArray( );

    /// <summary>The pixels clear of every redaction and its edge, row by row.</summary>
    private static byte[] AroundRedactions( RasterPixels pixels )
    {
        var kept = new List<byte>( );
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = 0; x < pixels.Width; x++ )
            {
                if ( !RedactedPage.IsUnderRedaction( x, y ) )
                {
                    kept.AddRange( Pixel( pixels, (x, y) ) );
                }
            }
        }

        return [.. kept];
    }

    private static byte[] Pixel( RasterPixels pixels, (int X, int Y) at ) =>
        pixels.Bgra.Span
            .Slice( (at.Y * pixels.Width + at.X) * BytesPerPixel, BytesPerPixel )
            .ToArray( );

    /// <summary>The rows of the lower half, which at a scale of 1.5 or more lie well clear of every redaction.</summary>
    private static ReadOnlySpan<byte> LowerHalf( RasterPixels pixels ) => pixels.Bgra.Span[(pixels.Height / 2 * pixels.Width * BytesPerPixel)..];

    /// <summary>A session whose active page is the transparent overlay with the redactions on it.</summary>
    private static Session Page( RedactedContent page )
    {
        var session = Session.Create( );
        var active = session.Document.Active with { Shapes = page.Shapes, UnnumberedQuestionMarks = page.Hidden };
        var scenes = session.Document.Scenes
            .Select( scene => scene.Id == active.Id ? active : scene )
            .ToImmutableArray( );

        return session with { Document = session.Document with { Scenes = scenes, Assets = Metadata( page ) } };
    }

    /// <summary>A session whose only page has the picture beneath its redactions.</summary>
    private static Session PicturePage( RedactedContent page )
    {
        var session = Session.Create( );
        var background = new ImageBackground( RedactedPage.Picture ) { Frame = new( 0, 0, RedactedPage.Width, RedactedPage.Height ) };
        var scene = session.Document.Scenes[0] with { Background = background, Shapes = page.Shapes };

        return session with { Document = session.Document with { Scenes = [scene], Assets = Metadata( page ) } };
    }

    private static ImmutableDictionary<AssetId, AssetInfo> Metadata( RedactedContent page ) => ImmutableDictionary<AssetId, AssetInfo>
        .Empty.Add( RedactedPage.Picture, page.Info( RedactedPage.Picture ) )
        .Add( RedactedPage.TilePicture, page.Info( RedactedPage.TilePicture ) );
}
