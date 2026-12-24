using SharpMarker.Domain;
using SharpMarker.Rendering;

namespace SharpMarker.AotChecks;

/// <summary>Wrapping, right-to-left text and the system's font fallback, laid out by the product's engine in the Native AOT build.</summary>
internal static class TextContracts
{
    private const float WrapWidth = 640;

    /// <summary>The least that joining lam and alef must save, so that rounding never counts as joining.</summary>
    private const float MinimumJoiningGain = 0.5f;

    internal static void Verify( string font )
    {
        var bytes = File.ReadAllBytes( font );
        var style = new TextStyle( "Sans", 16 );

        VerifyWrapping( bytes, style );
        VerifyArabic( bytes, style );

        Console.WriteLine( "Native text wrapping, font fallback and right-to-left contracts passed." );
    }

    private static void VerifyWrapping( byte[] font, TextStyle style )
    {
        using var text = new SkiaTextLayoutEngine( font );
        var paragraph = string.Concat( Enumerable.Repeat( "SharpMarker office café — ملاحظات 🙂 notes wrap at words. ", 24 ) );
        var lines = text.Layout( paragraph, style, WrapWidth ).Lines;

        Require( lines.Length > 1 && string.Concat( lines.Select( line => line.Text ) ) == paragraph, "Text wrapping" );
        Require( lines.All( line => line.Carets.All( caret => caret.X <= WrapWidth + 1 ) ), "Wrapped line width" );
    }

    /// <summary>
    /// The primary font has no Arabic. Lam and alef join into a narrower form only in a font that has them; the boxes that any other font
    /// draws for missing glyphs are as wide together as apart.
    /// </summary>
    private static void VerifyArabic( byte[] font, TextStyle style )
    {
        using var text = new SkiaTextLayoutEngine( font );
        var joined = text.Layout( "لا", style, null ).Size.Width;
        var apart = text.Layout( "ل", style, null ).Size.Width + text.Layout( "ا", style, null ).Size.Width;

        Require( joined < apart - MinimumJoiningGain, "Arabic font fallback" );

        var line = text.Layout( "ملاحظات", style, null ).Lines[0];

        Require( line.RightToLeft && line.Carets[0].X > line.Carets[^1].X, "Right-to-left text" );
    }

    private static void Require( bool condition, string name )
    {
        if ( !condition )
        {
            throw new InvalidOperationException( name );
        }
    }
}
