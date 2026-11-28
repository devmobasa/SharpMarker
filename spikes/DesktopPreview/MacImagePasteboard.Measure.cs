using System.Runtime.InteropServices;

namespace SharpMarker.DesktopPreview;

internal sealed unsafe partial class MacImagePasteboard
{
    private static readonly Lazy<nint> ImageIO = new( ( ) => NativeLibrary.Load( ImageIONames.Framework ) );

    /// <summary>ImageIO reads metadata without creating a decoded bitmap, before AppKit can allocate TIFF pixels.</summary>
    private static void ValidateImageHeader( nint data )
    {
        var source = CreateImageSource( data, 0 );
        if ( source == 0 )
        {
            throw new InvalidDataException( "The clipboard image header is invalid." );
        }

        try
        {
            var properties = CopyImageProperties( source, 0, 0 );
            if ( properties == 0 )
            {
                throw new InvalidDataException( "The clipboard image dimensions are unavailable." );
            }

            try
            {
                var width = ReadDimension( properties, ImageIONames.Width );
                var height = ReadDimension( properties, ImageIONames.Height );
                if ( !PreviewImageLimits.IsWithinDimensions( width, height ) )
                {
                    throw new InvalidDataException( "The clipboard image dimensions exceed the image limit." );
                }
            }
            finally
            {
                ReleaseCoreFoundation( properties );
            }
        }
        finally
        {
            ReleaseCoreFoundation( source );
        }
    }

    private static long ReadDimension( nint properties, string name )
    {
        var key = Marshal.ReadIntPtr( NativeLibrary.GetExport( ImageIO.Value, name ) );
        var number = DictionaryValue( properties, key );
        if ( number == 0 || !NumberValue( number, ImageIONames.SignedLongType, out var value ) )
        {
            throw new InvalidDataException( "The clipboard image dimension is invalid." );
        }

        return value;
    }

    private static class ImageIONames
    {
        internal const string Framework = "/System/Library/Frameworks/ImageIO.framework/ImageIO";

        internal const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        internal const string Width = "kCGImagePropertyPixelWidth";

        internal const string Height = "kCGImagePropertyPixelHeight";

        internal const int SignedLongType = 4;
    }

    [LibraryImport( ImageIONames.Framework, EntryPoint = "CGImageSourceCreateWithData" )]
    private static partial nint CreateImageSource( nint data, nint options );

    [LibraryImport( ImageIONames.Framework, EntryPoint = "CGImageSourceCopyPropertiesAtIndex" )]
    private static partial nint CopyImageProperties( nint source, nuint index, nint options );

    [LibraryImport( ImageIONames.CoreFoundation, EntryPoint = "CFDictionaryGetValue" )]
    private static partial nint DictionaryValue( nint dictionary, nint key );

    [LibraryImport( ImageIONames.CoreFoundation, EntryPoint = "CFNumberGetValue" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool NumberValue( nint number, int type, out long value );

    [LibraryImport( ImageIONames.CoreFoundation, EntryPoint = "CFRelease" )]
    private static partial void ReleaseCoreFoundation( nint value );
}
