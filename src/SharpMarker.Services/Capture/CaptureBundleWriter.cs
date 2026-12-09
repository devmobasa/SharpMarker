using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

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

    public CaptureBundle Save( string captures, string question, RasterPixels desktop, Session snapshot, Viewport view, Rect2? region,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, CaptureText text, CancellationToken stop, bool antialiasing = true, InkColors? colors = null,
        ImmutableArray<ShapeId> drawingOrder = default, CaptureReportDetails? diagnostics = null, bool directoryResolved = false )
    {
        stop.ThrowIfCancellationRequested( );
        var toPixels = Affine2.Scale( desktop.Width / view.Size.Width, desktop.Height / view.Size.Height );
        var crop = CropOf( desktop, view.Size, region, toPixels );
        var clean = CapturePixels.Png( desktop );
        if ( clean is null )
        {
            throw new ArgumentException( "The desktop pixels are invalid" );
        }

        var scene = snapshot.Document.Active;
        var report = diagnostics is not null;
        var (rendered, marksToPixels) = Render( desktop, clean, snapshot, view, toPixels, assets, antialiasing, colors, stop, report );
        var marks = CaptureBundleMarks.Read( scene, snapshot.Document, view, marksToPixels, crop, drawingOrder, stop, hideObscuredDetails: report );
        var image = CaptureBundleMarks.NumberedImage( Crop( rendered, desktop, crop ), marks, marksToPixels.M22, stop );
        var cleanImage = report ? null : Crop( clean, desktop, crop );

        return Publish( captures, question, image, cleanImage, marks, text, stop, diagnostics, directoryResolved );
    }

    private static PixelCrop CropOf( RasterPixels desktop, Size2 size, Rect2? region, Affine2 toPixels )
    {
        if ( region is null )
        {
            return new( 0, 0, desktop.Width, desktop.Height );
        }

        var logical = new Rect2( 0, 0, size.Width, size.Height );
        var raster = new Rect2( 0, 0, desktop.Width, desktop.Height );
        var pixels = logical.Encloses( region.Value ) ? toPixels.Transform( region.Value ).Intersect( raster ) : null;

        var output = new CaptureGeometry( null, 0, 0, desktop.Width, desktop.Height, desktop.Width, desktop.Height );
        var crop = pixels is { } mapped ? PixelCrop.FromOutputRegion( output, mapped, desktop.Width, desktop.Height ) : null;
        if ( crop is null )
        {
            throw new ArgumentException( "The region must lie inside the desktop" );
        }

        return crop.Value;
    }

    private static byte[] Crop( byte[] image, RasterPixels desktop, PixelCrop crop )
    {
        return crop.Width == desktop.Width && crop.Height == desktop.Height ? image : ExportPixels.Crop( image, crop );
    }

    private static (byte[] Image, Affine2 ToPixels) Render( RasterPixels desktop, byte[] clean, Session snapshot, Viewport view, Affine2 toPixels,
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
            return (clean, toPixels);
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

            return (reportImage, Affine2.Scale( scale, scale ));
        }

        var background = view.Frozen;
        if ( background is not { Verified: true } )
        {
            var asset = new AssetId( Convert.ToHexStringLower( SHA256.HashData( clean ) ) );
            background = new( asset, true );
        }

        var id = background.Asset;
        var frozen = view with { Frozen = background };

        ReadOnlyMemory<byte>? Read( AssetId asset ) => asset == id ? clean : assets( asset );

        var image = DocumentRaster.RenderOverDesktop( scene, frozen, desktop.Width, desktop.Height, toPixels, id, Read,
            asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing, stop, colors?.OverScreen( frozen ) );

        return (image, toPixels);
    }

    private CaptureBundle Publish( string captures, string question, byte[] image, byte[]? clean, CaptureBundleMark[] marks, CaptureText text,
        CancellationToken stop, CaptureReportDetails? diagnostics, bool directoryResolved )
    {
        stop.ThrowIfCancellationRequested( );

        var capturePath = Path.TrimEndingDirectorySeparator( directoryResolved ? captures : ConfigPaths.Expand( captures ) );
        var parent = diagnostics is null ? Path.GetDirectoryName( capturePath ) ?? capturePath : capturePath;
        var root = Path.Combine( parent, diagnostics is null ? DirectoryName : ReportDirectoryName );
        var storage = files ?? (diagnostics is null ? FileOperations.PrivateExports : ReportFiles);

        Directory.CreateDirectory( root );
        using var lease = storage.TryLock( Path.Combine( root, SharpMarker.Config.PathNames.Lock ) );
        stop.ThrowIfCancellationRequested( );
        if ( lease is null )
        {
            throw new IOException( "Could not lock the capture bundle folder." );
        }

        CaptureTemporaries.Collect( root, now, storage, bundleStaging: true );

        var name = Guid.NewGuid( ).ToString( SharpMarker.Config.GuidFormats.Compact );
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
            Write( storage, staging, SummaryName, Encoding.UTF8.GetBytes( CaptureBundleMarks.Summary( question, marks, guide ) ), stop );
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
        var manifest = new CaptureBundleManifest( marks );

        return JsonSerializer.SerializeToUtf8Bytes( manifest, CaptureBundleJson.Default.CaptureBundleManifest );
    }

    private static void Write( FileOperations storage, string folder, string name, byte[] data, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        storage.WriteNewFile( Path.Combine( folder, name ), stream => stream.Write( data ) );
    }
}
