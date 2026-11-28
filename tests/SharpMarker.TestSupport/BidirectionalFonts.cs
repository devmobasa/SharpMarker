namespace SharpMarker.TestSupport;

/// <summary>Licensed, closed font inputs for Arabic and Hebrew shaping proofs.</summary>
public static class BidirectionalFonts
{
    public static byte[] Hebrew( ) => Read( "NotoSansHebrew-Subset.ttf" );

    public static byte[] Arabic( ) => Read( "NotoSansArabic-Subset.ttf" );

    private static byte[] Read( string name ) => File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "Bidi", name ) );
}
