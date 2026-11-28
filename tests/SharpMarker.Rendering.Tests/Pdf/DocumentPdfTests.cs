using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Scenes as a PDF: a page per scene at the screen's size in points, a board grown to take in what is drawn beyond the screen, vectors
/// and lossless images, and a page with a redaction drawn as a picture so nothing it covers survives in the file.
/// </summary>
public sealed partial class DocumentPdfTests
{
    private static readonly Size2 Screen = new( 1280, 800 );

    private static readonly Rgba Whiteboard = new( 248, 249, 252 );

    /// <summary>The built-in boards, whose looks the pages on them are drawn with.</summary>
    private static readonly Document BuiltIns = BoardTemplates.Seed( BoardId.Overlay );

    /// <summary>What a test reads of a PDF from its uncompressed dictionaries.</summary>
    private sealed record PdfText( string Text )
    {
        internal (float Width, float Height)[] Pages =>
        [
            .. MediaBox
                .Matches( Text )
                .Select( match => (float.Parse( match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture ),
                    float.Parse( match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture )) )
        ];

        internal (int Width, int Height, string Filter)[] Images =>
        [
            .. Image
                .Matches( Text )
                .Select( match => (int.Parse( match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture ),
                    int.Parse( match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture ), match.Groups[3].Value) )
        ];

        internal bool Fonts => Text.Contains( "/FontFile", StringComparison.Ordinal );
    }

    private static readonly Regex MediaBox = new( @"/MediaBox \[0 0 ([\d.]+) ([\d.]+)\]", RegexOptions.CultureInvariant );

    /// <summary>An image's own dictionary; a soft mask, which holds only its alpha, has /DeviceGray and is left out.</summary>
    private static readonly Regex Image = new(
        @"/Subtype /Image\n/Width (\d+)\n/Height (\d+)\n/ColorSpace /DeviceRGB\n(?:/SMask \d+ 0 R\n)?/BitsPerComponent 8\n(?:/SMask \d+ 0 R\n)?/Filter (/\w+)",
        RegexOptions.CultureInvariant );
}
