using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

/// <summary>Public Quartz PDF calls; the document, context and bitmap remain on their importing worker.</summary>
internal sealed unsafe partial class MacPdfDocument : IPreviewPdfDocument
{
    private nint _document;

    private MacPdfDocument( nint document ) => _document = document;

    public bool IsUnlocked => DocumentIsUnlocked( _document );

    public int PageCount => checked(( int ) GetPageCount( _document ));

    internal static IPreviewPdfDocument Open( string path )
    {
        var bytes = Encoding.UTF8.GetBytes( Path.GetFullPath( path ) );
        fixed ( byte* pointer = bytes )
        {
            var url = CreateFileUrl( 0, pointer, bytes.Length, false );
            if ( url == 0 )
            {
                throw new InvalidDataException( "The PDF file URL could not be created." );
            }

            try
            {
                var document = CreateDocument( url );
                if ( document == 0 )
                {
                    throw new InvalidDataException( "The PDF could not be opened." );
                }

                return new MacPdfDocument( document );
            }
            finally
            {
                Release( url );
            }
        }
    }

    public byte[] RenderPage( int number, int dpi, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var page = GetPage( _document, ( nuint ) number );
        if ( page == 0 )
        {
            throw new InvalidDataException( "The PDF page could not be read." );
        }

        var size = PixelSize( page, dpi );
        using var bitmap = new SKBitmap( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        bitmap.Erase( SKColors.White );

        DrawPage( page, bitmap );
        stop.ThrowIfCancellationRequested( );

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, NativeNames.PngQuality );

        return encoded.ToArray( );
    }

    private static (int Width, int Height) PixelSize( nint page, int dpi )
    {
        var points = PagePoints( page );
        var scale = Math.Min( dpi / NativeNames.PointsPerInch, NativeNames.LongestPagePixels / Math.Max( points.Width, points.Height ) );
        var width = Math.Clamp( ( int ) Math.Ceiling( points.Width * scale ), 1, NativeNames.LongestPagePixels );
        var height = Math.Clamp( ( int ) Math.Ceiling( points.Height * scale ), 1, NativeNames.LongestPagePixels );

        return (width, height);
    }

    private static (double Width, double Height) PagePoints( nint page )
    {
        var box = GetBox( page, NativeNames.MediaBox );
        if ( !HasUsableBounds( box ) )
        {
            throw new InvalidDataException( "The PDF page dimensions are invalid." );
        }

        var width = box.Width;
        var height = box.Height;
        if ( Math.Abs( GetRotation( page ) % NativeNames.HalfTurnDegrees ) == NativeNames.QuarterTurnDegrees )
        {
            (width, height) = (height, width);
        }

        return (width, height);
    }

    private static bool HasUsableBounds( PdfRect box ) => double.IsFinite( box.X ) && double.IsFinite( box.Y ) &&
        double.IsFinite( box.Width ) && double.IsFinite( box.Height ) && box.Width > 0 && box.Height > 0;

    private static void DrawPage( nint page, SKBitmap bitmap )
    {
        var color = CreateColorSpace( );
        if ( color == 0 )
        {
            throw new InvalidDataException( "The PDF colour space could not be created." );
        }

        try
        {
            DrawInContext( page, bitmap, color );
        }
        finally
        {
            ReleaseColorSpace( color );
        }
    }

    private static void DrawInContext( nint page, SKBitmap bitmap, nint color )
    {
        var context = CreateContext( bitmap.GetPixels( ), ( nuint ) bitmap.Width, ( nuint ) bitmap.Height,
            NativeNames.BitsPerComponent, ( nuint ) bitmap.RowBytes, color, NativeNames.PremultipliedFirstLittleEndian );
        if ( context == 0 )
        {
            throw new InvalidDataException( "The PDF bitmap context could not be created." );
        }

        try
        {
            // The PDF drawing transform shrinks to fit but never enlarges; apply the raster density explicitly.
            var points = PagePoints( page );
            Scale( context, bitmap.Width / points.Width, bitmap.Height / points.Height );
            var target = new PdfRect( 0, 0, points.Width, points.Height );
            Concat( context, GetDrawingTransform( page, NativeNames.MediaBox, target, 0, true ) );
            DrawPdfPage( context, page );
        }
        finally
        {
            ReleaseContext( context );
        }
    }

    public void Dispose( )
    {
        if ( _document != 0 )
        {
            ReleaseDocument( _document );
            _document = 0;
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct PdfRect( double X, double Y, double Width, double Height );

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct PdfTransform( double A, double B, double C, double D, double Tx, double Ty );

    private static class NativeNames
    {
        internal const string Quartz = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        internal const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        internal const int MediaBox = 0;

        internal const int LongestPagePixels = 2400;

        internal const double PointsPerInch = 72;

        internal const int QuarterTurnDegrees = 90;

        internal const int HalfTurnDegrees = 180;

        internal const int BitsPerComponent = 8;

        internal const uint PremultipliedFirstLittleEndian = 0x2002;

        internal const int PngQuality = 100;
    }

    [LibraryImport( NativeNames.CoreFoundation, EntryPoint = "CFURLCreateFromFileSystemRepresentation" )]
    private static partial nint CreateFileUrl( nint allocator, byte* bytes, nint length, [MarshalAs( UnmanagedType.I1 )] bool directory );

    [LibraryImport( NativeNames.CoreFoundation, EntryPoint = "CFRelease" )]
    private static partial void Release( nint value );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFDocumentCreateWithURL" )]
    private static partial nint CreateDocument( nint url );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFDocumentRelease" )]
    private static partial void ReleaseDocument( nint document );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFDocumentIsUnlocked" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool DocumentIsUnlocked( nint document );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFDocumentGetNumberOfPages" )]
    private static partial nuint GetPageCount( nint document );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFDocumentGetPage" )]
    private static partial nint GetPage( nint document, nuint number );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFPageGetBoxRect" )]
    private static partial PdfRect GetBox( nint page, int box );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFPageGetRotationAngle" )]
    private static partial int GetRotation( nint page );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPDFPageGetDrawingTransform" )]
    private static partial PdfTransform GetDrawingTransform( nint page, int box, PdfRect rect, int rotate, [MarshalAs( UnmanagedType.I1 )] bool preserve );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGColorSpaceCreateDeviceRGB" )]
    private static partial nint CreateColorSpace( );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGColorSpaceRelease" )]
    private static partial void ReleaseColorSpace( nint color );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGBitmapContextCreate" )]
    private static partial nint CreateContext( nint data, nuint width, nuint height, nuint bits, nuint rowBytes, nint color, uint flags );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextRelease" )]
    private static partial void ReleaseContext( nint context );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextConcatCTM" )]
    private static partial void Concat( nint context, PdfTransform transform );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextScaleCTM" )]
    private static partial void Scale( nint context, double x, double y );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextDrawPDFPage" )]
    private static partial void DrawPdfPage( nint context, nint page );
}
