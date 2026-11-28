using System.Xml.Linq;
using SharpMarker.Config;
using SharpMarker.Diagnostics;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSmokeScenario
{
    private async Task<MacSmokeEvent> ExportPng( )
    {
        ConfigureExports( InkBasename );
        Session.Execute( CommandNames.SaveCanvasPng );
        await WaitForSlot( OperationSlot.Export );
        var path = Artifact( MacSmokeProtocol.PngFile );
        using var bitmap = SKBitmap.Decode( path );
        var viewport = Session.Controller.State.Viewport;
        var width = ( int ) MathF.Ceiling( viewport.Size.Width * Session.Scale );
        var height = ( int ) MathF.Ceiling( viewport.Size.Height * Session.Scale );
        Require( bitmap is not null && bitmap.Width == width && bitmap.Height == height, "PNG device-pixel dimensions differ." );
        Require( bitmap!.Pixels.Any( pixel => pixel.Alpha > 0 ), "Export contains no ink pixels." );

        return new( MacSmokeProtocol.Png, MacSmokeProtocol.Pass, "Device-pixel dimensions and nontransparent ink decoded.",
            [MacSmokeProtocol.PngFile], width, height );
    }

    private async Task<MacSmokeEvent> ExportPdf( )
    {
        Session.VectorFileRequested = ( _, _ ) => Task.FromResult<string?>( Artifact( MacSmokeProtocol.PdfFile ) );
        Session.Execute( CommandNames.SaveScenePdf );
        await Session.VectorWork;
        RequireActivity( OperationSlot.Export );
        var pages = await Task.Run( ( ) =>
        {
            using var pdf = MacPdfDocument.Open( Artifact( MacSmokeProtocol.PdfFile ) );

            return pdf.PageCount;
        } );
        Require( pages == 1, "PDF must contain exactly one page." );

        return Success( MacSmokeProtocol.Pdf, "Exported PDF has exactly one page.", MacSmokeProtocol.PdfFile );
    }

    private async Task<MacSmokeEvent> ExportSvg( )
    {
        Session.VectorFileRequested = ( _, _ ) => Task.FromResult<string?>( Artifact( MacSmokeProtocol.SvgFile ) );
        Session.Execute( CommandNames.ExportSvgPage );
        await Session.VectorWork;
        RequireActivity( OperationSlot.Export );
        var svg = XDocument.Load( Artifact( MacSmokeProtocol.SvgFile ) );
        Require( svg.Root?.Name.LocalName == SvgRoot && svg.Descendants( ).Any( node => node.Name.LocalName == SvgImage ),
            "SVG root or embedded image missing." );
        var viewport = Session.Controller.State.Viewport;
        var width = ( int ) MathF.Ceiling( viewport.Size.Width * Session.Scale );
        var height = ( int ) MathF.Ceiling( viewport.Size.Height * Session.Scale );
        var reason = "SVG parses with vector shapes and the embedded image.";
        if ( !svg.Descendants( ).Any( node => node.Name.LocalName == SvgPath ) )
        {
            ValidateSvgPicture( svg, width, height );
            reason = "SVG parses; shared raster fallback decoded with pen and rectangle ink at the export dimensions.";
        }

        return new( MacSmokeProtocol.Svg, MacSmokeProtocol.Pass, reason, [MacSmokeProtocol.SvgFile], width, height );
    }

    private void ValidateSvgPicture( XDocument svg, int width, int height )
    {
        var href = svg
            .Descendants( )
            .Where( node => node.Name.LocalName == SvgImage )
            .SelectMany( node => node.Attributes( ) )
            .Single( attribute => attribute.Name.LocalName == SvgHref ).Value;
        Require( href.StartsWith( PngDataPrefix, StringComparison.Ordinal ), "SVG raster fallback is not PNG." );
        using var bitmap = SKBitmap.Decode( Convert.FromBase64String( href[PngDataPrefix.Length..] ) );
        Require( bitmap is not null && bitmap.Width == width && bitmap.Height == height, "SVG raster dimensions differ." );
        Require( HasInkIn( bitmap!, InkLeft, InkTop, InkRight, InkBottom ), "SVG raster is missing the pen stroke." );
        Require( HasInkIn( bitmap!, RectangleLeft, InkTop, RectangleRight, InkBottom ), "SVG raster is missing the rectangle." );
    }

    private bool HasInkIn( SKBitmap bitmap, float left, float top, float right, float bottom )
    {
        for ( var y = ( int ) (top * Session.Scale); y < bottom * Session.Scale; y++ )
        {
            for ( var x = ( int ) (left * Session.Scale); x < right * Session.Scale; x++ )
            {
                if ( bitmap.GetPixel( x, y ).Alpha > 0 )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private async Task<MacSmokeEvent> ImportPdf( )
    {
        await Task.Run( ( ) => WritePdf( Artifact( MacSmokeProtocol.InputPdf ) ) );
        var original = Session.Snapshot;
        var before = original.Document.Scenes.Length;
        Session.PdfFileRequested = _ => Task.FromResult<string?>( Artifact( MacSmokeProtocol.InputPdf ) );
        Session.Execute( CommandNames.ImportPdf );
        await Session.PdfWork;
        RequireActivity( OperationSlot.PdfImport );
        Require( Session.Snapshot.Document.Scenes.Length == before + PdfPages, "Import did not add two pages." );
        Require( Session.Snapshot.Document.PagesOf( Session.Snapshot.Document.ActiveBoard.Id ).Count( ) == PdfPages, "Imported board has wrong page count." );
        Session.Restore( original );

        return Success( MacSmokeProtocol.ImportPdf, "Generated two-page PDF imported through the engine as two image pages.", MacSmokeProtocol.InputPdf );
    }

    private async Task<MacSmokeEvent> ExportReplay( )
    {
        var encoder = PreviewReplayEncoder.Resolve( File.Exists );
        var runner = new PreviewProcessRunner( );
        var available = await runner.RunAsync( encoder, ["-version"], new( TimeSpan.FromSeconds( EncoderProbeSeconds ) ) );
        if ( !available.Success )
        {
            return new( MacSmokeProtocol.Replay, MacSmokeProtocol.Skip, "Optional ffmpeg is unavailable: " + available.Error );
        }

        ConfigureExports( ReplayBasename );
        Session.Execute( CommandNames.ExportReplayGif );
        Session.Handle( new KeyEvent( Session.Now, KeyCode.S, "", true, false, Modifiers.Ctrl ) );
        await Session.ReplayWork;
        RequireActivity( OperationSlot.ReplayExport );
        var decoded = await runner.RunAsync( encoder, ["-v", "error", "-i", Artifact( MacSmokeProtocol.ReplayFile ), "-f", "null", "-"],
            new( TimeSpan.FromSeconds( MacSmokeProtocol.TimeoutSeconds ) ) );
        Require( decoded.Success, "ffmpeg could not decode GIF: " + decoded.Error );

        return Success( MacSmokeProtocol.Replay, "Engine replay GIF exported and all frames decoded by ffmpeg.", MacSmokeProtocol.ReplayFile );
    }

    private void ConfigureExports( string basename )
    {
        var authored = Session.Preferences.Authored;
        var capture = authored.Capture with
        {
            ScreenshotDirectory = _options.Output,
            FilenameTemplate = basename,
            PdfFilenameTemplate = basename,
            CopyToClipboard = false,
            ExitAfterCapture = false
        };
        var drawing = authored.Drawing with { ReplayAnimateStrokes = false, ReplayHoldFirstSeconds = 0, ReplayHoldLastSeconds = 0 };
        Session.ApplyPreferences( Session.Preferences with { Authored = authored with { Capture = capture, Drawing = drawing } } );
    }

    private async Task WaitForSlot( OperationSlot slot )
    {
        var deadline = DateTime.UtcNow.AddSeconds( MacSmokeProtocol.TimeoutSeconds );
        while ( Session.Controller.State.Operations.IsBusy( slot ) )
        {
            Require( DateTime.UtcNow < deadline, "Operation timed out: " + slot );
            await Task.Delay( PollMilliseconds );
        }

        RequireActivity( slot );
    }

    private void RequireActivity( OperationSlot slot )
    {
        var activity = LatestActivity( Session, slot );
        Require( activity is { State: ActivityState.Done }, "Operation did not complete successfully: " + slot + ". " + Session.Controller.State.Notices.Text );
    }

    private static ActivityEntry LatestActivity( PreviewSession session, OperationSlot slot )
    {
        var history = session.Controller.State.Operations.History;
        for ( var index = 0; index < history.Count; index++ )
        {
            if ( history[index].Kind == slot )
            {
                return history[index];
            }
        }

        throw new InvalidDataException( "No operation was admitted: " + slot );
    }

    private static void WritePdf( string path )
    {
        using var stream = File.Create( path );
        using var pdf = SKDocument.CreatePdf( stream );
        foreach ( var colour in new[] { SKColors.Red, SKColors.Blue } )
        {
            var page = pdf.BeginPage( PdfSidePoints, PdfSidePoints );
            page.Clear( colour );
            pdf.EndPage( );
        }

        pdf.Close( );
    }

    private const string InkBasename = "ink";

    private const string ReplayBasename = "replay";

    private const string SvgRoot = "svg";

    private const string SvgPath = "path";

    private const string SvgImage = "image";

    private const string SvgHref = "href";

    private const string PngDataPrefix = "data:image/png;base64,";

    private const int PdfPages = 2;

    private const int PdfSidePoints = 72;

    private const int EncoderProbeSeconds = 5;

    private const int PollMilliseconds = 10;
}
