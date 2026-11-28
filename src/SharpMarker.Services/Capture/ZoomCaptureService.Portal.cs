using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Capture;

public sealed partial class ZoomCaptureService
{
    private const int BgraBytesPerPixel = 4;

    private static ZoomCaptureResult MapPortalImage( byte[] png, PortalCaptureLayout? layout )
    {
        var pixels = CapturePixels.Decode( png );
        if ( pixels is null )
        {
            return new( null, false, WorkerNoticeId.DesktopBackgroundUnavailable );
        }

        if ( layout is null || layout.Others.IsDefault )
        {
            return new( null, false, WorkerNoticeId.PortalDesktopLayoutUnknown );
        }

        CaptureGeometry[] outputs = [layout.Active, .. layout.Others];
        var crop = PortalOutputMapping.Resolve( outputs, layout.Active, pixels.Value.Width, pixels.Value.Height, layout.CurrentDesktop );
        if ( crop is null )
        {
            return new( null, false, WorkerNoticeId.PortalDesktopLayoutUnknown );
        }

        var cropped = CropPortalPixels( pixels.Value, crop.Value );
        var encoded = CapturePixels.Encode( cropped, FormatNames.Png );
        if ( encoded is null )
        {
            return new( null, false, WorkerNoticeId.DesktopBackgroundUnavailable );
        }

        var lowerResolution = cropped.Width < layout.Active.NativeWidth || cropped.Height < layout.Active.NativeHeight;

        return new( encoded, false, null ) { LowerResolution = lowerResolution };
    }

    private static RasterPixels CropPortalPixels( RasterPixels pixels, PortalOutputCrop crop )
    {
        if ( crop == new PortalOutputCrop( 0, 0, pixels.Width, pixels.Height ) )
        {
            return pixels;
        }

        var stride = crop.Width * BgraBytesPerPixel;
        var bytes = new byte[stride * crop.Height];
        for ( var row = 0; row < crop.Height; row++ )
        {
            var offset = ((crop.Y + row) * pixels.Width + crop.X) * BgraBytesPerPixel;
            pixels.Bgra.Span
                .Slice( offset, stride )
                .CopyTo( bytes.AsSpan( row * stride ) );
        }

        return new( crop.Width, crop.Height, bytes );
    }
}
