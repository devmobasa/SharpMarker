using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling;

internal static class MacSmokeArtifacts
{
    internal static MacSmokeEvent Validate( MacSmokeEvent item, string root )
    {
        if ( item.Status != MacSmokeProtocol.Pass )
        {
            return item;
        }

        try
        {
            var expected = ExpectedFile( item.Step );
            if ( expected is null )
            {
                return item;
            }

            if ( item.Artifacts is not [var name] || name != expected )
            {
                throw new InvalidDataException( "Missing or unexpected artifact name." );
            }

            var path = Path.Combine( root, name );
            var file = new FileInfo( path );
            if ( !file.Exists || file.Length is <= 0 or > MaximumArtifactBytes || file.LinkTarget is not null )
            {
                throw new InvalidDataException( "Artifact is missing, linked, empty or oversized." );
            }

            ValidateFormat( item, path );

            return item;
        }
        catch ( Exception error ) when ( IsValidationError( error ) )
        {
            return item with { Status = MacSmokeProtocol.Fail, Reason = "Disk validation: " + error.Message };
        }
    }

    private static bool IsValidationError( Exception error ) => error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or
        System.Xml.XmlException or ArgumentException or InvalidOperationException or KeyNotFoundException or OverflowException or FormatException;

    private static string? ExpectedFile( string step ) => step switch
    {
        MacSmokeProtocol.Png => MacSmokeProtocol.PngFile,
        MacSmokeProtocol.Pdf => MacSmokeProtocol.PdfFile,
        MacSmokeProtocol.Svg => MacSmokeProtocol.SvgFile,
        MacSmokeProtocol.SessionSave => MacSmokeProtocol.SessionFile,
        MacSmokeProtocol.Replay => MacSmokeProtocol.ReplayFile,
        MacSmokeProtocol.ImportPdf => MacSmokeProtocol.InputPdf,
        MacSmokeProtocol.Capture => ScreenPng,
        MacSmokeProtocol.Recording => ScreenVideo,
        _ => null
    };

    private static void ValidateFormat( MacSmokeEvent item, string path )
    {
        switch ( item.Step )
        {
            case MacSmokeProtocol.Png:
            case MacSmokeProtocol.Capture:
                MacSmokePng.Validate( File.ReadAllBytes( path ), item.Width, item.Height );

                break;
            case MacSmokeProtocol.Pdf:
            case MacSmokeProtocol.ImportPdf:
                var pdf = Encoding.Latin1.GetString( File.ReadAllBytes( path ) );
                var pages = item.Step == MacSmokeProtocol.Pdf ? 1 : ImportedPages;
                Require( pdf.StartsWith( "%PDF-", StringComparison.Ordinal ) && pdf.Contains( "%%EOF", StringComparison.Ordinal ) &&
                    Regex.Matches( pdf, PdfPagePattern ).Count == pages, "PDF header, trailer or page count differs." );

                break;
            case MacSmokeProtocol.Svg:
                var svg = XDocument.Load( path );
                ValidateSvg( svg, item.Width, item.Height );

                break;
            case MacSmokeProtocol.SessionSave:
                using ( var session = JsonDocument.Parse( File.ReadAllBytes( path ) ) )
                {
                    var kind = session.RootElement
                        .GetProperty( "kind" )
                        .GetString( );
                    Require( kind == SessionKind,
                        "Session envelope has the wrong kind." );
                    var assets = session.RootElement
                        .GetProperty( "assetsDir" )
                        .GetString( );
                    Require( HasAssetsDirectory( path, assets ), "Session asset directory missing." );
                }

                break;
            case MacSmokeProtocol.Replay:
                var gif = File.ReadAllBytes( path );
                ReadOnlySpan<byte> gifBytes = gif;
                Require( gifBytes.StartsWith( "GIF89a"u8 ) && gif[^1] == GifTrailer, "GIF header or trailer is invalid." );

                break;
            case MacSmokeProtocol.Recording:
                var video = File.ReadAllBytes( path );
                Require( HasMp4Header( video ), "MP4 header missing." );

                break;
        }
    }

    private static void ValidateSvg( XDocument svg, int width, int height )
    {
        var images = svg
            .Descendants( SvgNamespace + SvgImage )
            .ToArray( );
        Require( svg.Root?.Name == SvgNamespace + SvgRoot && images.Length > 0, "SVG root or embedded image missing." );
        if ( svg.Descendants( SvgNamespace + SvgPath ).Any( ) )
        {
            return;
        }

        var href = images
            .SelectMany( node => node.Attributes( ) )
            .Single( attribute => attribute.Name.LocalName == SvgHref ).Value;
        Require( href.StartsWith( PngDataPrefix, StringComparison.Ordinal ), "SVG raster fallback is not PNG." );
        var png = Convert.FromBase64String( href[PngDataPrefix.Length..] );
        MacSmokePng.Validate( png, width, height );
    }

    private static bool HasMp4Header( byte[] video )
    {
        if ( video.Length < Mp4HeaderBytes )
        {
            return false;
        }

        var kind = video.AsSpan( Mp4BoxTypeOffset, Mp4BoxTypeBytes );

        return kind.SequenceEqual( "ftyp"u8 );
    }

    private static void Require( bool condition, string message )
    {
        if ( !condition )
        {
            throw new InvalidDataException( message );
        }
    }

    private static bool HasAssetsDirectory( string path, string? assets ) => assets is not null && Path.GetFileName( assets ) == assets &&
        Directory.Exists( Path.Combine( Path.GetDirectoryName( path )!, assets ) );

    private const long MaximumArtifactBytes = 256L * 1024 * 1024;

    private const string SessionKind = "wayscriber.session";

    private const string PdfPagePattern = @"/Type /Page\b";

    private const string ScreenPng = "screen.png";

    private const string ScreenVideo = "screen.mp4";

    private const string SvgRoot = "svg";

    private const string SvgPath = "path";

    private const string SvgImage = "image";

    private const string SvgHref = "href";

    private const string PngDataPrefix = "data:image/png;base64,";

    private const int ImportedPages = 2;

    private const byte GifTrailer = 0x3b;

    private const int Mp4HeaderBytes = 12;

    private const int Mp4BoxTypeOffset = 4;

    private const int Mp4BoxTypeBytes = 4;

    private static readonly XNamespace SvgNamespace = "http://www.w3.org/2000/svg";
}
