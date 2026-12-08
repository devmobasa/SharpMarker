#:package SkiaSharp

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SkiaSharp;

// Renders the Mac app icon, packaging/icons/application.icns, from the application artwork in packaging/icons/application.svg: the
// pencil on a dark rounded square laid out on Apple's 1024-point app icon grid. iconutil packs the sizes, so this runs on macOS.
if ( args is not [var root] || !Directory.Exists( root ) )
{
    Console.WriteLine( "Usage: dotnet run --file tools/RenderMacAppIcon.cs -- <repository root>" );
    Console.WriteLine( "Writes packaging/icons/application.icns from packaging/icons/application.svg. Needs macOS for iconutil." );

    return 2;
}

var icons = Path.Combine( root, "packaging", "icons" );
var artwork = ReadArtwork( Path.Combine( icons, "application.svg" ) );

var iconset = Path.Combine( Path.GetTempPath( ), $"wayscriber-{Guid.NewGuid( ):N}.iconset" );
Directory.CreateDirectory( iconset );

try
{
    foreach ( var (name, pixels) in IconsetEntries( ) )
    {
        WritePng( artwork, pixels, Path.Combine( iconset, name ) );
    }

    var output = Path.Combine( icons, "application.icns" );
    var exit = RunIconutil( iconset, output );
    if ( exit != 0 )
    {
        Console.Error.WriteLine( $"iconutil failed with exit code {exit}." );

        return 1;
    }

    Console.WriteLine( output );

    return 0;
}
finally
{
    Directory.Delete( iconset, recursive: true );
}

// The file names iconutil expects in an .iconset folder, with each image's size in pixels.
static IEnumerable<(string Name, int Pixels)> IconsetEntries( )
{
    foreach ( var points in new[] { 16, 32, 128, 256, 512 } )
    {
        yield return ($"icon_{points}x{points}.png", points);
        yield return ($"icon_{points}x{points}@2x.png", points * 2);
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

static void WritePng( Artwork artwork, int pixels, string path )
{
    using var surface = SKSurface.Create( new SKImageInfo( pixels, pixels, SKColorType.Rgba8888, SKAlphaType.Premul ) );
    var canvas = surface.Canvas;
    canvas.Clear( SKColors.Transparent );
    canvas.Scale( pixels / Grid.Canvas );

    DrawPlate( canvas );
    DrawPencil( canvas, artwork );

    using var image = surface.Snapshot( );
    using var png = image.Encode( SKEncodedImageFormat.Png, 100 );
    using var file = File.Create( path );
    png.SaveTo( file );
}

// The rounded square that every macOS app icon sits on, with a soft shadow below it, as Apple's icon grid lays it out.
static void DrawPlate( SKCanvas canvas )
{
    var plate = SKRect.Create( Grid.Inset, Grid.Inset, Grid.Plate, Grid.Plate );

    using var shadow = new SKPaint( );
    shadow.IsAntialias = true;
    shadow.Color = new SKColor( 0, 0, 0, 90 );
    shadow.MaskFilter = SKMaskFilter.CreateBlur( SKBlurStyle.Normal, Grid.ShadowBlur );
    canvas.DrawRoundRect( OffsetDown( plate, Grid.ShadowOffset ), Grid.Corner, Grid.Corner, shadow );

    using var fill = new SKPaint( );
    fill.IsAntialias = true;
    fill.Shader = SKShader.CreateLinearGradient( new( 0, plate.Top ), new( 0, plate.Bottom ),
        [new SKColor( 0x34, 0x34, 0x3B ), new SKColor( 0x16, 0x16, 0x1A )], SKShaderTileMode.Clamp );
    canvas.DrawRoundRect( plate, Grid.Corner, Grid.Corner, fill );
}

static SKRect OffsetDown( SKRect rect, float distance )
{
    var moved = rect;
    moved.Offset( 0, distance );

    return moved;
}

// The pencil, filled and outlined as the SVG draws it, scaled to fit the artwork box in the middle of the plate.
static void DrawPencil( SKCanvas canvas, Artwork artwork )
{
    var bounds = artwork.Shape.TightBounds;
    var scale = Grid.Artwork / Math.Max( bounds.Width, bounds.Height );

    canvas.Save( );
    canvas.Translate( Grid.Canvas / 2, Grid.Canvas / 2 );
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

static int RunIconutil( string iconset, string output )
{
    using var process = System.Diagnostics.Process.Start( "/usr/bin/iconutil", ["--convert", "icns", "--output", output, iconset] );
    if ( process is null )
    {
        throw new InvalidOperationException( "iconutil did not start." );
    }

    process.WaitForExit( );

    return process.ExitCode;
}

internal sealed record Artwork( SKPath Shape, SKColor Colour, float StrokeWidth );

/// <summary>Apple's macOS app icon grid in points of a 1024-point canvas.</summary>
internal static class Grid
{
    public const float Canvas = 1024;

    /// <summary>The rounded square's side; the margin around it leaves room for the shadow.</summary>
    public const float Plate = 824;

    public const float Inset = (Canvas - Plate) / 2;

    public const float Corner = 185.4f;

    public const float ShadowBlur = 14;

    public const float ShadowOffset = 10;

    /// <summary>The longer side of the pencil's box, centred on the plate.</summary>
    public const float Artwork = 500;
}
