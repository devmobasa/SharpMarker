using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

public sealed record CaptureBundle( string Bundle, string Image, string Marks, int MarkCount );

/// <summary>Publishes a still capture from a chrome-free desktop raster and an immutable drawing snapshot.</summary>
public sealed class CaptureBundleWriter( DateTimeOffset now, FileOperations? files = null )
{
    private readonly FileOperations _files = files ?? FileOperations.PrivateExports;

    private const string DirectoryName = "capture-bundles";

    internal const string StagingPrefix = ".";

    private const string ReadyName = "ready";

    private const string ImageName = "image.png";

    private const string CleanImageName = "image-clean.png";

    private const string MarksName = "marks.json";

    private const string SummaryName = "summary.md";

    public CaptureBundle Save( string captures, string question, RasterPixels desktop, Session snapshot, Viewport view, Rect2? region,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, CaptureText text, CancellationToken stop, bool antialiasing = true, InkColors? colors = null,
        ImmutableArray<ShapeId> drawingOrder = default )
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
        var rendered = Render( desktop, clean, snapshot, view, toPixels, assets, antialiasing, colors, stop );
        var marks = CaptureBundleMarks.Read( scene, snapshot.Document, view, toPixels, crop, drawingOrder, stop );
        var image = CaptureBundleMarks.NumberedImage( Crop( rendered, desktop, crop ), marks, stop );

        return Publish( captures, question, image, Crop( clean, desktop, crop ), marks, text, stop );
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

    private static byte[] Render( RasterPixels desktop, byte[] clean, Session snapshot, Viewport view, Affine2 toPixels,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, bool antialiasing, InkColors? colors, CancellationToken stop )
    {
        var scene = snapshot.Document.Active;
        if ( scene.Shapes.IsEmpty )
        {
            return clean;
        }

        if ( ExportPreparationService.MissingImage( scene, snapshot.Document.Assets, assets ) is not null )
        {
            throw new ArgumentException( "A drawing image is unavailable" );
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

        return DocumentRaster.RenderOverDesktop( scene, frozen, desktop.Width, desktop.Height, toPixels, id, Read,
            asset => snapshot.Document.Assets.GetValueOrDefault( asset ), antialiasing, stop, colors?.OverScreen( frozen ) );
    }

    private CaptureBundle Publish( string captures, string question, byte[] image, byte[] clean, CaptureBundleMark[] marks, CaptureText text,
        CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        var capturePath = Path.TrimEndingDirectorySeparator( ConfigPaths.Expand( captures ) );
        var parent = Path.GetDirectoryName( capturePath ) ?? capturePath;
        var root = Path.Combine( parent, DirectoryName );

        Directory.CreateDirectory( root );
        using var lease = _files.TryLock( Path.Combine( root, SharpMarker.Config.PathNames.Lock ) );
        stop.ThrowIfCancellationRequested( );
        if ( lease is null )
        {
            throw new IOException( "Could not lock the capture bundle folder." );
        }

        CaptureTemporaries.Collect( root, now, _files, bundleStaging: true );

        var name = Guid.NewGuid( ).ToString( SharpMarker.Config.GuidFormats.Compact );
        var staging = Path.Combine( root, $"{StagingPrefix}{name}" );
        var bundle = Path.Combine( root, name );

        _files.CreatePrivateDirectory( staging );
        try
        {
            Write( staging, ImageName, image, stop );
            Write( staging, CleanImageName, clean, stop );
            Write( staging, MarksName, Manifest( marks ), stop );
            Write( staging, SummaryName, Encoding.UTF8.GetBytes( CaptureBundleMarks.Summary( question, marks, text ) ), stop );
            Write( staging, ReadyName, [], stop );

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

    private void Write( string folder, string name, byte[] data, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        _files.WriteNewFile( Path.Combine( folder, name ), stream => stream.Write( data ) );
    }
}
