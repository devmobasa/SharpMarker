using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;

namespace Wayscriber.Services.Capture;

public sealed record CaptureBundle( string Bundle, string Image, string Marks, int MarkCount );

public sealed record CaptureReportDetails( string DebugInfo, string Refusals );

/// <summary>Publishes a still capture from a chrome-free desktop raster and an immutable drawing snapshot.</summary>
public sealed class CaptureBundleWriter( DateTimeOffset now, FileOperations? files = null )
{
    private static readonly FileOperations ReportFiles = FileOperations.Durable with
    {
        CreatePrivateDirectory = FileOperations.PrivateExports.CreatePrivateDirectory
    };

    private const string DirectoryName = "capture-bundles";

    private const string ReportDirectoryName = "problem-reports";

    internal const string StagingPrefix = ".";

    private const string ReadyName = "ready";

    internal const string ImageName = "image.png";

    private const string CleanImageName = "image-clean.png";

    internal const string MarksName = "marks.json";

    private const string SummaryName = "summary.md";

    private const string DebugInfoName = "debug-info.txt";

    private const string RefusalsName = "refusals.txt";

    private const int PngQuality = 100;

    public CaptureBundle Save( string captures, string question, RasterPixels desktop, Session snapshot, Viewport view, Rect2? region,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, CaptureText text, CancellationToken stop, bool antialiasing = true, InkColors? colors = null,
        ImmutableArray<ShapeId> drawingOrder = default, CaptureReportDetails? diagnostics = null, bool directoryResolved = false )
    {
        stop.ThrowIfCancellationRequested( );
        var toPixels = Affine2.Scale( desktop.Width / view.Size.Width, desktop.Height / view.Size.Height );
        var crop = PixelCrop.InViewport( view.Size, desktop.Width, desktop.Height, region, toPixels );
        if ( crop is null )
        {
            throw new ArgumentException( "The region must lie inside the desktop" );
        }

        if ( !IsValidDesktop( desktop ) )
        {
            throw new ArgumentException( "The desktop pixels are invalid" );
        }

        var scene = snapshot.Document.Active;
        var report = diagnostics is not null;
        var rendered = Render( desktop, snapshot, view, toPixels, assets, antialiasing, colors, stop, report );
        var marks = CaptureBundleMarks.Read( scene, snapshot.Document, view, rendered.ToPixels, crop.Value, drawingOrder, stop, hideObscuredDetails: report,
            text.HiddenText );

        var image = FinishImage( rendered, desktop, crop.Value, marks, stop );
        byte[]? cleanImage = null;
        if ( !report )
        {
            cleanImage = rendered.IsCleanDesktop && !CaptureBundleMarks.HasNumberedMarks( marks ) ? image : EncodeCrop( desktop, crop.Value );
        }

        return Publish( captures, question, image, cleanImage, marks, text, stop, diagnostics, directoryResolved );
    }

    private static bool IsValidDesktop( RasterPixels desktop ) =>
        desktop is { Width: > 0, Height: > 0 } && desktop.Bgra.Length == ( long ) desktop.Width * desktop.Height * CapturePixels.BytesPerPixel;

    private static byte[] FinishImage( RenderedBundle rendered, RasterPixels desktop, PixelCrop crop, CaptureBundleMark[] marks, CancellationToken stop )
    {
        if ( rendered.Pixels is { } pixels )
        {
            using var cropped = ExportPixels.CropBitmap( pixels, crop );
            CaptureBundleMarks.PaintBadges( cropped, marks, rendered.ToPixels.M22, stop );

            return EncodeBitmap( cropped );
        }

        var png = rendered.Png!;
        var full = crop.Width == desktop.Width && crop.Height == desktop.Height;
        if ( full && !CaptureBundleMarks.HasNumberedMarks( marks ) )
        {
            return png;
        }

        using var bitmap = full ? ExportPixels.Decode( png, immutable: false ) : CropDecoded( png, crop );
        CaptureBundleMarks.PaintBadges( bitmap, marks, rendered.ToPixels.M22, stop );

        return EncodeBitmap( bitmap );
    }

    private static SKBitmap CropDecoded( byte[] png, PixelCrop crop )
    {
        using var decoded = ExportPixels.Decode( png, immutable: false );
        if ( crop is { Left: < 0 } or { Top: < 0 } || crop.Right > decoded.Width || crop.Bottom > decoded.Height || crop.Width <= 0 || crop.Height <= 0 )
        {
            throw new ArgumentException( "The crop must contain at least one source pixel inside the image" );
        }

        var subset = new SKBitmap( );
        if ( !decoded.ExtractSubset( subset, new SKRectI( crop.Left, crop.Top, crop.Right, crop.Bottom ) ) )
        {
            subset.Dispose( );

            throw new ArgumentException( "The crop could not be extracted" );
        }

        return subset;
    }

    private static byte[] EncodeCrop( RasterPixels source, PixelCrop crop )
    {
        using var bitmap = ExportPixels.CropBitmap( source, crop );

        return EncodeBitmap( bitmap );
    }

    private static byte[] EncodeBitmap( SKBitmap bitmap )
    {
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, PngQuality );
        if ( encoded is null )
        {
            throw new ArgumentException( "The desktop pixels are invalid" );
        }

        return encoded.ToArray( );
    }

    private static RenderedBundle Render( RasterPixels desktop, Session snapshot, Viewport view, Affine2 toPixels,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, bool antialiasing, InkColors? colors, CancellationToken stop, bool report )
    {
        var scene = snapshot.Document.Active;
        if ( report )
        {
            scene = scene with { Shapes = [.. scene.Shapes.Select( RedactionKind.Secured )] };
        }

        var backdrop = report ? snapshot.Document.BackdropOf( scene ) : Backdrop.Live;
        var useFrozen = report && backdrop.IsLive && view is { Zoom: > 1 } or { Frozen: not null };
        if ( backdrop.IsLive && !useFrozen && scene.Shapes.IsEmpty )
        {
            return new( desktop, null, toPixels, IsCleanDesktop: true );
        }

        var missingFrozen = useFrozen && (view.Frozen is not { Verified: true } frozenScreen || assets( frozenScreen.Asset ) is not { IsEmpty: false });
        if ( missingFrozen || ExportPreparationService.MissingImage( scene, snapshot.Document.Assets, assets ) is not null )
        {
            throw new ArgumentException( "A drawing image is unavailable" );
        }

        if ( !backdrop.IsLive || useFrozen )
        {
            var shown = backdrop.IsLive ? view : view with { Frozen = null };

            var reportImage = DocumentRaster.Render( scene, backdrop, shown, desktop.Width, desktop.Height, assets,
                asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing: antialiasing, stop: stop, colors: colors?.OverScreen( shown ) );

            // Match the compositor's scale when positioning report marks.
            var scale = TargetPixelSize.ScaleFor( shown.Size, desktop.Width, desktop.Height );

            return new( null, reportImage, Affine2.Scale( scale, scale ), IsCleanDesktop: false );
        }

        var background = view.Frozen is { Verified: true } ? view.Frozen : new( CapturePixels.Desktop, true );
        var id = background.Asset;
        var frozen = view with { Frozen = background };
        if ( view.Zoom == 1 && view.Pan == default )
        {
            var pixels = DocumentRaster.RenderOverDesktop( scene, frozen, toPixels, id, desktop, assets,
                asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing, stop, colors?.OverScreen( frozen ) );

            return new( pixels, null, toPixels, IsCleanDesktop: false );
        }

        var clean = CapturePixels.Png( desktop );
        if ( clean is null )
        {
            throw new ArgumentException( "The desktop pixels are invalid" );
        }

        ReadOnlyMemory<byte>? Read( AssetId asset ) => asset == id ? clean : assets( asset );

        var image = DocumentRaster.RenderOverDesktop( scene, frozen, desktop.Width, desktop.Height, toPixels, id, Read,
            asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing, stop, colors?.OverScreen( frozen ) );

        return new( null, image, toPixels, IsCleanDesktop: false );
    }

    private readonly record struct RenderedBundle( RasterPixels? Pixels, byte[]? Png, Affine2 ToPixels, bool IsCleanDesktop );

    private CaptureBundle Publish( string captures, string question, byte[] image, byte[]? clean, CaptureBundleMark[] marks, CaptureText text,
        CancellationToken stop, CaptureReportDetails? diagnostics, bool directoryResolved )
    {
        stop.ThrowIfCancellationRequested( );

        var capturePath = Path.TrimEndingDirectorySeparator( directoryResolved ? captures : ConfigPaths.Expand( captures ) );
        var parent = diagnostics is null ? Path.GetDirectoryName( capturePath ) ?? capturePath : capturePath;
        var root = Path.Combine( parent, diagnostics is null ? DirectoryName : ReportDirectoryName );
        var storage = files ?? (diagnostics is null ? FileOperations.PrivateExports : ReportFiles);

        Directory.CreateDirectory( root );
        using var lease = storage.TryLock( Path.Combine( root, Wayscriber.Config.PathNames.Lock ) );
        stop.ThrowIfCancellationRequested( );
        if ( lease is null )
        {
            throw new IOException( "Could not lock the capture bundle folder." );
        }

        CaptureTemporaries.Collect( root, now, storage, bundleStaging: true );

        var name = Guid.NewGuid( ).ToString( Wayscriber.Config.GuidFormats.Compact );
        var staging = Path.Combine( root, $"{StagingPrefix}{name}" );
        var bundle = Path.Combine( root, name );

        storage.CreatePrivateDirectory( staging );
        try
        {
            Write( storage, staging, ImageName, image, stop );
            if ( clean is not null )
            {
                Write( storage, staging, CleanImageName, clean, stop );
            }

            Write( storage, staging, MarksName, Manifest( marks ), stop );
            var guide = diagnostics is null ? text.BundleReadingGuide : text.ProblemReportReadingGuide;
            var summary = CaptureBundleMarks.Summary( question, marks, guide, text.UnnumberedMarksHeading );

            Write( storage, staging, SummaryName, Encoding.UTF8.GetBytes( summary ), stop );
            if ( diagnostics is not null )
            {
                Write( storage, staging, DebugInfoName, Encoding.UTF8.GetBytes( diagnostics.DebugInfo ), stop );
                Write( storage, staging, RefusalsName, Encoding.UTF8.GetBytes( diagnostics.Refusals ), stop );
            }

            Write( storage, staging, ReadyName, [], stop );

            stop.ThrowIfCancellationRequested( );
            Directory.Move( staging, bundle );
        }
        finally
        {
            if ( Directory.Exists( staging ) )
            {
                Directory.Delete( staging, recursive: true );
            }
        }

        return new( bundle, Path.Combine( bundle, ImageName ), Path.Combine( bundle, MarksName ), marks.Length );
    }

    private static byte[] Manifest( CaptureBundleMark[] marks )
    {
        var firstUnnumbered = Array.FindIndex( marks, static mark => mark.Number is null );
        var manifest = new CaptureBundleManifest( marks, null );
        if ( firstUnnumbered >= 0 )
        {
            manifest = new( marks[..firstUnnumbered], marks[firstUnnumbered..] );
        }

        return JsonSerializer.SerializeToUtf8Bytes( manifest, CaptureBundleJson.Default.CaptureBundleManifest );
    }

    private static void Write( FileOperations storage, string folder, string name, byte[] data, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        storage.WriteNewFile( Path.Combine( folder, name ), stream => stream.Write( data ) );
    }
}
