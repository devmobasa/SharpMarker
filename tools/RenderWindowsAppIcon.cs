#:package SkiaSharp
#:package SkiaSharp.NativeAssets.Linux

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SkiaSharp;

// Renders the Windows application icon, packaging/icons/application.ico, from packaging/icons/application.svg as a multi-size PNG-in-ICO.
if ( args is not [var root] || !Directory.Exists( root ) )
{
    Console.WriteLine( "Usage: dotnet run --file tools/RenderWindowsAppIcon.cs -- <repository root>" );
    Console.WriteLine( "Writes packaging/icons/application.ico from packaging/icons/application.svg." );

    return 2;
}

var icons = Path.Combine( root, "packaging", "icons" );
var artwork = ReadArtwork( Path.Combine( icons, "application.svg" ) );
var output = Path.Combine( icons, "application.ico" );

WriteIco( artwork, output );
Console.WriteLine( output );

return 0;

static void WriteIco( Artwork artwork, string path )
{
    var sizes = IconLayout.Sizes;
    var images = new byte[sizes.Length][];
    for ( var i = 0; i < sizes.Length; i++ )
    {
        images[i] = RenderPng( artwork, sizes[i] );
    }

    using var file = File.Create( path );
    using var writer = new BinaryWriter( file );

    // ICONDIR header: reserved (0), type (1 = ICO), image count.
    writer.Write( ( ushort ) 0 );
    writer.Write( IcoFormat.IconType );
    writer.Write( ( ushort ) images.Length );

    var offset = ( uint ) (IcoFormat.HeaderBytes + IcoFormat.EntryBytes * images.Length);
    for ( var i = 0; i < images.Length; i++ )
    {
        var size = sizes[i];
        var encoded = size == IcoFormat.LargeDimensionSentinelPixels ? ( byte ) 0 : ( byte ) size;
        var length = ( uint ) images[i].Length;

        // ICONDIRENTRY: width, height, palette count, reserved, planes, bit count, byte length, byte offset.
        writer.Write( encoded );
        writer.Write( encoded );
        writer.Write( ( byte ) 0 );
        writer.Write( ( byte ) 0 );
        writer.Write( IcoFormat.Planes );
        writer.Write( IcoFormat.BitsPerPixel );
        writer.Write( length );
        writer.Write( offset );

        offset += length;
    }

    foreach ( var image in images )
    {
        writer.Write( image );
    }
}

static Artwork ReadArtwork( string path )
{
    var svg = XDocument.Load( path );
    var element = svg.Descendants( )
        .Single( item => item.Name.LocalName == "path" );

    var data = element.Attribute( "d" )?.Value;
    if ( data is null )
    {
        throw new InvalidDataException( "The application artwork has no path data." );
    }

    var shape = SKPath.ParseSvgPathData( data );
    if ( shape is null )
    {
        throw new InvalidDataException( "The application artwork's path data does not parse." );
    }

    shape.Transform( ReadTranslation( element.Attribute( "transform" )?.Value ) );
    var colour = SKColor.Parse( element.Attribute( "fill" )?.Value ?? "#FFAA00" );
    var strokeWidth = float.Parse( element.Attribute( "stroke-width" )?.Value ?? "0", CultureInfo.InvariantCulture );

    return new( shape, colour, strokeWidth );
}

// The artwork places its path with a single translate( x y ); anything else is refused rather than drawn wrongly.
static SKMatrix ReadTranslation( string? transform )
{
    if ( transform is null )
    {
        return SKMatrix.Identity;
    }

    var match = Regex.Match( transform, @"^translate\(\s*(-?[\d.]+)[\s,]+(-?[\d.]+)\s*\)$" );
    if ( !match.Success )
    {
        throw new InvalidDataException( $"Unsupported artwork transform: {transform}" );
    }

    var x = float.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture );
    var y = float.Parse( match.Groups[2].Value, CultureInfo.InvariantCulture );

    return SKMatrix.CreateTranslation( x, y );
}

static byte[] RenderPng( Artwork artwork, int pixels )
{
    using var surface = SKSurface.Create( new SKImageInfo( pixels, pixels, SKColorType.Rgba8888, SKAlphaType.Premul ) );
    var canvas = surface.Canvas;
    canvas.Clear( SKColors.Transparent );
    canvas.Scale( pixels / IconLayout.Canvas );

    DrawPlate( canvas );
    DrawPencil( canvas, artwork );

    using var image = surface.Snapshot( );
    using var png = image.Encode( SKEncodedImageFormat.Png, IconLayout.PngQuality );

    return png.ToArray( );
}

static void DrawPlate( SKCanvas canvas )
{
    var plate = SKRect.Create( IconLayout.Inset, IconLayout.Inset, IconLayout.Plate, IconLayout.Plate );

    using var fill = new SKPaint( );
    fill.IsAntialias = true;
    fill.Shader = SKShader.CreateLinearGradient( new( 0, plate.Top ), new( 0, plate.Bottom ),
        [new SKColor( 0x34, 0x34, 0x3B ), new SKColor( 0x16, 0x16, 0x1A )], SKShaderTileMode.Clamp );
    canvas.DrawRoundRect( plate, IconLayout.Corner, IconLayout.Corner, fill );
}

static void DrawPencil( SKCanvas canvas, Artwork artwork )
{
    var bounds = artwork.Shape.TightBounds;
    var scale = IconLayout.Artwork / Math.Max( bounds.Width, bounds.Height );

    canvas.Save( );
    canvas.Translate( IconLayout.Canvas / 2, IconLayout.Canvas / 2 );
    canvas.Scale( scale );
    canvas.Translate( -bounds.MidX, -bounds.MidY );

    using var paint = new SKPaint( );
    paint.IsAntialias = true;
    paint.Color = artwork.Colour;
    paint.Style = SKPaintStyle.StrokeAndFill;
    paint.StrokeWidth = artwork.StrokeWidth;
    paint.StrokeJoin = SKStrokeJoin.Round;
    canvas.DrawPath( artwork.Shape, paint );

    canvas.Restore( );
}

internal sealed record Artwork( SKPath Shape, SKColor Colour, float StrokeWidth );

internal static class IcoFormat
{
    public const ushort IconType = 1;

    public const int HeaderBytes = 6;

    public const int EntryBytes = 16;

    public const ushort Planes = 1;

    public const ushort BitsPerPixel = 32;

    public const int LargeDimensionSentinelPixels = 256;
}

internal static class IconLayout
{
    public static readonly int[] Sizes = [16, 24, 32, 48, 64, 128, 256];

    public const float Canvas = 256;

    public const float Plate = 232;

    public const float Inset = (Canvas - Plate) / 2;

    public const float Corner = 52;

    public const float Artwork = 148;

    public const int PngQuality = 100;
}
