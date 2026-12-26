using System.Security.Cryptography;
using Avalonia.Media;

namespace SharpMarker.Configurator.Tests;

internal static class ChineseFontFixture
{
    internal const string Family = "avares://SharpMarker.Configurator.Tests/CatalogueFonts#Noto Sans CJK SC";

    internal const string LatinFamily = "avares://SharpMarker.Configurator.Tests/Fonts#Liberation Sans";

    private static readonly Lock CatalogueCoverageLock = new( );

    private static bool _catalogueCoverageVerified;

    internal static void AssertCatalogueCoverageOnce( )
    {
        lock ( CatalogueCoverageLock )
        {
            if ( _catalogueCoverageVerified )
            {
                return;
            }

            AssertCatalogueCoverage( );
            _catalogueCoverageVerified = true;
        }
    }

    internal static void AssertCatalogueCoverage( )
    {
        var face = new Typeface( new FontFamily( Family ) ).GlyphTypeface;
        var input = File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures", "InterfaceLanguages", "catalogue-scalars.txt" ) );
        foreach ( var scalar in input.EnumerateRunes( ) )
        {
            if ( !System.Text.Rune.IsControl( scalar ) )
            {
                Assert.NotEqual( ( ushort ) 0, face.CharacterToGlyphMap.GetGlyph( scalar.Value ) );
            }
        }
    }

    internal static void AssertCatalogueTypeface( GlyphTypeface typeface )
    {
        // Avalonia may create separate wrappers for synthetic weight. Compare the actual font stream, not wrapper identity or a family name.
        Assert.True( typeface.PlatformTypeface.TryGetStream( out var stream ) );
        Assert.NotNull( stream );

        using ( stream )
        {
            var bytes = File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory,
                "Fixtures", "InterfaceLanguages", "NotoSansCJKsc-Catalogue.otf" ) );
            Assert.Equal( SHA256.HashData( bytes ), SHA256.HashData( stream ) );
        }
    }
}
