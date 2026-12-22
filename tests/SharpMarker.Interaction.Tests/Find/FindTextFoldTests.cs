using System.Globalization;
using System.Text;
using CsCheck;
using SharpMarker.Interaction.Find;

namespace SharpMarker.Interaction.Tests;

/// <summary>What Find treats as the same text, checked against the normalisation of the culture data the test host has and the app does not.</summary>
public sealed class FindTextFoldTests
{
    private static readonly char[] Composed = [.. Enumerable.Range( 0, 0xFFFE ).Select( code => ( char ) code ).Where( IsComposed )];

    [Theory]
    [InlineData( "résumé", "resume" )]
    [InlineData( "re\u0301sume\u0301", "resume" )]
    [InlineData( "ＣＡＦＥ\u0301", "CAFE" )]
    [InlineData( "Tiếng Việt", "Tieng Viet" )]
    [InlineData( "άνθρωπος ᾳ", "ανθρωπος α" )]
    [InlineData( "ёлка йод ї", "елка иод і" )]
    [InlineData( "x\u0302\u0323", "x" )]
    [InlineData( "straße Ærø łódź", "straße Ærø łodz" )]
    [InlineData( "か\u3099き は\u309A", "がき ぱ" )]
    [InlineData( "\u1112\u1161\u11AB\u1100\u1173\u11AF", "한글" )]
    [InlineData( "ก\u0E49 \u0928\u093F \u05E9\u05B8", "ก\u0E49 \u0928\u093F \u05E9\u05B8" )]
    [InlineData( "\u0301a", "\u0301a" )]
    [InlineData( "1\uFE0F\u20E3", "1\uFE0F\u20E3" )]
    [InlineData( "\uD800é\uFFFE", "\uD800e\uFFFE" )]
    [InlineData( "", "" )]
    public void AccentsGoInThreeScriptsAndOtherMarksJoinTheirLetters( string text, string folded )
    {
        Assert.Equal( folded, FindTextFold.Fold( text ) );
    }

    [Fact]
    public void EveryComposedCharacterFoldsLikeItsParts( )
    {
        Assert.NotEmpty( Composed );
        Assert.All( Composed, character =>
        {
            var text = character.ToString( );
            var expected = Reference( text );

            Assert.Equal( expected, FindTextFold.Fold( text ) );
            Assert.Equal( expected, FindTextFold.Fold( text.Normalize( NormalizationForm.FormD ) ) );
        } );
    }

    [Fact]
    public void MixedTextFoldsTheSameComposedAndDecomposed( )
    {
        const string plain = "aeozоω文한か1-";

        // No language puts a vowel sign of another script behind a Latin, Greek or Cyrillic letter, where the first half of it would be an accent.
        var letters = Composed
            .Where( character => !IsMark( character ) )
            .ToArray( );

        var composed = Gen.Int[0, letters.Length - 1].Select( index => letters[index] );

        Gen.OneOf( composed, Gen.Int[0, plain.Length - 1].Select( index => plain[index] ) )
            .Array[0, 30]
            .Sample( characters =>
            {
                var text = new string( characters );
                var expected = Reference( text );

                Assert.Equal( expected, FindTextFold.Fold( text ) );
                Assert.Equal( expected, FindTextFold.Fold( text.Normalize( NormalizationForm.FormD ) ) );
            } );
    }

    private static bool IsComposed( char character )
    {
        if ( char.IsSurrogate( character ) )
        {
            return false;
        }

        var text = character.ToString( );

        return text.Normalize( NormalizationForm.FormD ) != text && (text.IsNormalized( ) || IsAccentedLetter( text.Normalize( )[0] ));
    }

    private static bool IsMark( char character ) =>
        CharUnicodeInfo.GetUnicodeCategory( character ) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    /// <summary>The decomposed text without the marks on Latin, Greek and Cyrillic letters, composed again.</summary>
    private static string Reference( string text )
    {
        var kept = new StringBuilder( );
        var accented = false;
        foreach ( var character in text.Normalize( NormalizationForm.FormD ) )
        {
            var isMark = CharUnicodeInfo.GetUnicodeCategory( character ) == UnicodeCategory.NonSpacingMark;
            if ( isMark && accented )
            {
                continue;
            }

            kept.Append( character );
            accented = IsAccentedLetter( character );
        }

        return kept.ToString( ).Normalize( );
    }

    private static bool IsAccentedLetter( char character )
    {
        return char.IsLetter( character ) && character is <= '\u02AF' or (>= '\u0370' and <= '\u052F') or (>= '\u1E00' and <= '\u1FFF');
    }
}
