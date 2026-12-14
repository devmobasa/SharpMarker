using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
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

    private static readonly AssetId Picture = new( new string( 'b', 64 ) );

    private static readonly DateTimeOffset BundleNow = new( 2026, 12, 1, 12, 0, 0, TimeSpan.Zero );

    private static readonly ExportPlan Plan = new( RedactedPage.Width, RedactedPage.Height, 1, null, null );

    /// <summary>The region a capture or recognition picks: most of the page, across both redactions.</summary>
    private static readonly Rect2 Region = new( 20, 20, 380, 280 );

    private static readonly Point2 Centre = new( RedactedPage.Width / 2f, RedactedPage.Height / 2f );

    /// <summary>A desktop pixel under the rectangle redaction at a scale from 1.5 to 2.</summary>
    private static readonly (int X, int Y) UnderRectangle = (165, 135);

    /// <summary>The page over the frozen desktop at 100%.</summary>
    private static Viewport Desktop( ) => new( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( Picture, true ) };

    private static Func<AssetId, ReadOnlyMemory<byte>?> Assets( byte[] png ) => asset => asset == Picture ? png : null;

    private static RasterPixels Pixels( byte[] png )
    {
        var pixels = CapturePixels.Decode( png );
        if ( pixels is null )
        {
            throw new ArgumentException( "The pattern did not decode", nameof( png ) );
        }

        return pixels.Value;
    }

    private static byte[] ScreenshotPng( RedactionMode mode, byte[] png )
    {
        var pixels = Pixels( png );
        var session = Page( mode );
        var result = AnnotatedDesktopCapture.Compose( new( pixels, true, null ), pixels, session, session.Document.Active, Desktop( ), Assets( png ), true,
            null, TestContext.Current.CancellationToken );

        return CapturePixels.Png( result.Pixels!.Value )!;
    }

    private static byte[] RegionCapturePng( RedactionMode mode, byte[] png )
    {
        var image = RegionReviewPreparation.Prepare( Pixels( png ), Page( mode ), Desktop( ), Region, Assets( png ), true,
            TestContext.Current.CancellationToken );

        return image.Region!.Drawings!.Png.ToArray( );
    }

    private static async Task<byte[]> ExportPngAsync( RedactionMode mode, byte[] png )
    {
        var scene = Page( mode ).Document.Active;
        var prepared = await new ExportPreparationService( ).PrepareAsync( scene, Backdrop.Live, Desktop( ), Plan,
            ImmutableDictionary<AssetId, AssetInfo>.Empty, Assets( png ), true, TestContext.Current.CancellationToken );

        return Assert
            .IsType<ReviewImage>( prepared.Value )
            .Png.ToArray( );
    }

    /// <summary>The sanitized copy of a page whose picture lies beneath its redactions.</summary>
    private static byte[] SanitizedCopyPng( RedactionMode mode, byte[] png )
    {
        var copy = SanitizedCopyService.Prepare( PicturePage( mode, png ), new( RedactedPage.Width, RedactedPage.Height ), Assets( png ),
            TestContext.Current.CancellationToken );

        return Assert
            .Single( copy.Assets )
            .Value;
    }

    /// <summary>A copied selection of a picture and the redactions over it.</summary>
    private static byte[] SelectionPng( RedactionMode mode, byte[] png )
    {
        var picture = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = Picture,
            Size = new( RedactedPage.Width, RedactedPage.Height ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Image )
        };

        var metadata = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( Picture, PictureInfo( png ) );

        return SelectionImageExporter.Render( [picture, .. RedactedPage.Redactions( mode )], metadata, Assets( png ), 1,
            stop: TestContext.Current.CancellationToken );
    }

    /// <summary>The marked image of a capture bundle: the desktop with the page's marks.</summary>
    private static byte[] BundlePng( RedactionMode mode, byte[] png )
    {
        var captures = Directory.CreateTempSubdirectory( "sharp-redaction-bundle-" );
        try
        {
            var bundle = new CaptureBundleWriter( BundleNow ).Save( Path.Combine( captures.FullName, "screenshots" ), Question, Pixels( png ),
                Page( mode ), new( new( RedactedPage.Width, RedactedPage.Height ) ), Region, Assets( png ), UiText.English.Capture,
                TestContext.Current.CancellationToken );

            return File.ReadAllBytes( bundle.Image );
        }
        finally
        {
            captures.Delete( true );
        }
    }

    /// <summary>The image of a problem report taken over the frozen desktop: the desktop under the page's marks, its redactions secured.</summary>
    private static byte[] ProblemReportPng( RedactionMode mode, byte[] png )
    {
        var reports = Directory.CreateTempSubdirectory( "sharp-redaction-report-" );
        try
        {
            var details = new CaptureReportDetails( Question, Question );
            var bundle = new CaptureBundleWriter( BundleNow ).Save( reports.FullName, Question, Pixels( png ), Page( mode ), Desktop( ), null, Assets( png ),
                UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: details, directoryResolved: true );

            return File.ReadAllBytes( bundle.Image );
        }
        finally
        {
            reports.Delete( true );
        }
    }

    /// <summary>The frames that a replay of the picture page hands to the encoder.</summary>
    private static byte[] ReplayFrames( RedactionMode mode, byte[] png )
    {
        var session = PicturePage( mode, png );
        var page = session.Document.Active;
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) );
        var request = new SaveReplay( new( 1 ), session, page.Id, [page, page], view, ReplayFormat.Mp4, [ReplayStepMilliseconds], ReplayOptions, Title,
            Title, Title );

        var plan = ReplayPlan.For( view.Size, request.StepMilliseconds, request.Format, request.Options );
        using var frames = new MemoryStream( );
        ReplayExportService.WriteFrames( frames, request, plan, Assets( png ), null, null, TestContext.Current.CancellationToken );

        return frames.ToArray( );
    }

    /// <summary>The picture of the page that a Markdown export writes beside its document.</summary>
    private static byte[] MarkdownPng( RedactionMode mode, byte[] png )
    {
        var exports = Directory.CreateTempSubdirectory( "sharp-redaction-markdown-" );
        try
        {
            var session = PicturePage( mode, png );
            var pages = ImmutableArray.Create( new PdfScene( session.Document.Active.Id, new( new( RedactedPage.Width, RedactedPage.Height ) ) ) );
            var label = UiText.English.CommandPanel.MarkdownExport[MarkdownExportTextKey.PageLabel];
            var request = new SaveBoardMarkdown( new( 1 ), session, pages, [""], Title ) { PageLabelFormat = label };
            var capture = new CaptureConfig { ScreenshotDirectory = exports.FullName, PdfFilenameTemplate = Title };

            var saved = new MarkdownExportService( ).Save( request, capture, new( ), 1, Assets( png ), BundleNow, TestContext.Current.CancellationToken );
            var document = Assert.IsType<CaptureFileResult.Published>( saved ).Path;

            return File.ReadAllBytes( Path.Combine( Path.GetDirectoryName( document )!, "page-01.png" ) );
        }
        finally
        {
            exports.Delete( true );
        }
    }

    /// <summary>What copy text from screen hands to the recognizer for the page.</summary>
    private static byte[] RecognizedPng( RedactionMode mode, byte[] png ) =>
        new ScreenTextSource( Page( mode ), Desktop( ), Picture )
            .Covered( png, TestContext.Current.CancellationToken )
            .ToArray( );

    /// <summary>The same for a frozen desktop held as pixels, as the Windows preview holds it.</summary>
    private static byte[] RecognizedPixels( RedactionMode mode, byte[] png )
    {
        var source = new ScreenTextSource( Page( mode ), Desktop( ), Picture );

        var covered = source.Covered( Pixels( png ), TestContext.Current.CancellationToken );

        return Assert
            .NotNull( covered )
            .Bgra.ToArray( );
    }

    /// <summary>What recognition reads of the secured page over one version of what lies beneath, picked in <paramref name="view"/>.</summary>
    private static byte[] Recognized( Beneath beneath, Viewport view ) =>
        new ScreenTextSource( Page( RedactionMode.Secure ), view, Picture )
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
    private static Session Page( RedactionMode mode )
    {
        var session = Session.Create( );
        var active = session.Document.Active with { Shapes = RedactedPage.Redactions( mode ) };
        var scenes = session.Document.Scenes
            .Select( scene => scene.Id == active.Id ? active : scene )
            .ToImmutableArray( );

        return session with { Document = session.Document with { Scenes = scenes } };
    }

    /// <summary>A session whose only page has the picture beneath its redactions.</summary>
    private static Session PicturePage( RedactionMode mode, byte[] png )
    {
        var session = Session.Create( );
        var background = new ImageBackground( Picture ) { Frame = new( 0, 0, RedactedPage.Width, RedactedPage.Height ) };
        var page = session.Document.Scenes[0] with { Background = background, Shapes = RedactedPage.Redactions( mode ) };

        return session with
        {
            Document = session.Document with { Scenes = [page], Assets = session.Document.Assets.Add( Picture, PictureInfo( png ) ) }
        };
    }

    private static AssetInfo PictureInfo( byte[] png ) => new( Picture, "image/png", RedactedPage.Width, RedactedPage.Height, png.Length );
}
