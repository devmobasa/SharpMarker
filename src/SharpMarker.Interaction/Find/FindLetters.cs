using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Find;

/// <summary>
/// The letters Find treats as one: a letter and its accents in Latin, Greek and Cyrillic, and in every other script a letter written as one character
/// or as a base with its marks behind it. The app runs without culture data, where <see cref="string.Normalize( )"/> changes nothing, so the
/// tables are here. They cover every composed character up to U+FFFF.
/// </summary>
internal static class FindLetters
{
    /// <summary>A plain letter, a space and the accented letters found with it.</summary>
    private const string AccentedLetters = """
        A ÀÁÂÃÄÅĀĂĄǍǞǠǺȀȂȦḀẠẢẤẦẨẪẬẮẰẲẴẶÅ
        B ḂḄḆ
        C ÇĆĈĊČḈ
        D ĎḊḌḎḐḒ
        E ÈÉÊËĒĔĖĘĚȄȆȨḔḖḘḚḜẸẺẼẾỀỂỄỆ
        F Ḟ
        G ĜĞĠĢǦǴḠ
        H ĤȞḢḤḦḨḪ
        I ÌÍÎÏĨĪĬĮİǏȈȊḬḮỈỊ
        J Ĵ
        K ĶǨḰḲḴK
        L ĹĻĽḶḸḺḼ
        M ḾṀṂ
        N ÑŃŅŇǸṄṆṈṊ
        O ÒÓÔÕÖŌŎŐƠǑǪǬȌȎȪȬȮȰṌṎṐṒỌỎỐỒỔỖỘỚỜỞỠỢ
        P ṔṖ
        R ŔŖŘȐȒṘṚṜṞ
        S ŚŜŞŠȘṠṢṤṦṨ
        T ŢŤȚṪṬṮṰ
        U ÙÚÛÜŨŪŬŮŰŲƯǓǕǗǙǛȔȖṲṴṶṸṺỤỦỨỪỬỮỰ
        V ṼṾ
        W ŴẀẂẄẆẈ
        X ẊẌ
        Y ÝŶŸȲẎỲỴỶỸ
        Z ŹŻŽẐẒẔ
        a àáâãäåāăąǎǟǡǻȁȃȧḁạảấầẩẫậắằẳẵặ
        b ḃḅḇ
        c çćĉċčḉ
        d ďḋḍḏḑḓ
        e èéêëēĕėęěȅȇȩḕḗḙḛḝẹẻẽếềểễệ
        f ḟ
        g ĝğġģǧǵḡ
        h ĥȟḣḥḧḩḫẖ
        i ìíîïĩīĭįǐȉȋḭḯỉị
        j ĵǰ
        k ķǩḱḳḵ
        l ĺļľḷḹḻḽ
        m ḿṁṃ
        n ñńņňǹṅṇṉṋ
        o òóôõöōŏőơǒǫǭȍȏȫȭȯȱṍṏṑṓọỏốồổỗộớờởỡợ
        p ṕṗ
        r ŕŗřȑȓṙṛṝṟ
        s śŝşšșṡṣṥṧṩ
        t ţťțṫṭṯṱẗ
        u ùúûüũūŭůűųưǔǖǘǚǜȕȗṳṵṷṹṻụủứừửữự
        v ṽṿ
        w ŵẁẃẅẇẉẘ
        x ẋẍ
        y ýÿŷȳẏẙỳỵỷỹ
        z źżžẑẓẕ
        Æ ǢǼ
        Ø Ǿ
        æ ǣǽ
        ø ǿ
        ſ ẛ
        Ʒ Ǯ
        ʒ ǯ
        Α ΆἈἉἊἋἌἍἎἏᾈᾉᾊᾋᾌᾍᾎᾏᾸᾹᾺΆᾼ
        Ε ΈἘἙἚἛἜἝῈΈ
        Η ΉἨἩἪἫἬἭἮἯᾘᾙᾚᾛᾜᾝᾞᾟῊΉῌ
        Ι ΊΪἸἹἺἻἼἽἾἿῘῙῚΊ
        Ο ΌὈὉὊὋὌὍῸΌ
        Ρ Ῥ
        Υ ΎΫὙὛὝὟῨῩῪΎ
        Ω ΏὨὩὪὫὬὭὮὯᾨᾩᾪᾫᾬᾭᾮᾯῺΏῼΩ
        α άἀἁἂἃἄἅἆἇὰάᾀᾁᾂᾃᾄᾅᾆᾇᾰᾱᾲᾳᾴᾶᾷ
        ε έἐἑἒἓἔἕὲέ
        η ήἠἡἢἣἤἥἦἧὴήᾐᾑᾒᾓᾔᾕᾖᾗῂῃῄῆῇ
        ι ΐίϊἰἱἲἳἴἵἶἷὶίιῐῑῒΐῖῗ
        ο όὀὁὂὃὄὅὸό
        ρ ῤῥ
        υ ΰϋύὐὑὒὓὔὕὖὗὺύῠῡῢΰῦῧ
        ω ώὠὡὢὣὤὥὦὧὼώᾠᾡᾢᾣᾤᾥᾦᾧῲῳῴῶῷ
        ϒ ϓϔ
        І Ї
        А ӐӒ
        Г Ѓ
        Е ЀЁӖ
        Ж ӁӜ
        З Ӟ
        И ЍЙӢӤ
        К Ќ
        О Ӧ
        У ЎӮӰӲ
        Ч Ӵ
        Ы Ӹ
        Э Ӭ
        а ӑӓ
        г ѓ
        е ѐёӗ
        ж ӂӝ
        з ӟ
        и йѝӣӥ
        к ќ
        о ӧ
        у ўӯӱӳ
        ч ӵ
        ы ӹ
        э ӭ
        і ї
        Ѵ Ѷ
        ѵ ѷ
        Ә Ӛ
        ә ӛ
        Ө Ӫ
        ө ӫ
        """;

    /// <summary>In hexadecimal, a mark and then each base it joins, followed directly by the character the two make.</summary>
    private const string JoiningMarks = """
        0300 1FBF1FCD 1FFE1FDD 00A81FED
        0301 00A80385 1FBF1FCE 1FFE1FDE
        0338 2190219A 2192219B 219421AE 21D021CD 21D421CE 21D221CF 22032204 22082209 220B220C 22232224 22252226 223C2241 22432244 22452247
        0338 22482249 003D2260 22612262 224D226D 003C226E 003E226F 22642270 22652271 22722274 22732275 22762278 22772279 227A2280 227B2281
        0338 22822284 22832285 22862288 22872289 22A222AC 22A822AD 22A922AE 22AB22AF 227C22E0 227D22E1 229122E2 229222E3 22B222EA 22B322EB
        0338 22B422EC 22B522ED
        0342 00A81FC1 1FBF1FCF 1FFE1FDF
        0653 06270622
        0654 06270623 06480624 064A0626 06D506C0 06C106C2 06D206D3
        0655 06270625
        093C 09280929 09300931 09330934
        09BE 09C709CB
        09D7 09C709CC
        0B3E 0B470B4B
        0B56 0B470B48
        0B57 0B470B4C
        0BBE 0BC60BCA 0BC70BCB
        0BD7 0B920B94 0BC60BCC
        0C56 0C460C48
        0CC2 0CC60CCA
        0CD5 0CBF0CC0 0CC60CC7 0CCA0CCB
        0CD6 0CC60CC8
        0D3E 0D460D4A 0D470D4B
        0D57 0D460D4C
        0DCA 0DD90DDA 0DDC0DDD
        0DCF 0DD90DDC
        0DDF 0DD90DDE
        102E 10251026
        1B35 1B051B06 1B071B08 1B091B0A 1B0B1B0C 1B0D1B0E 1B111B12 1B3A1B3B 1B3C1B3D 1B3E1B40 1B3F1B41 1B421B43
        3099 304B304C 304D304E 304F3050 30513052 30533054 30553056 30573058 3059305A 305B305C 305D305E 305F3060 30613062 30643065 30663067
        3099 30683069 306F3070 30723073 30753076 30783079 307B307C 30463094 309D309E 30AB30AC 30AD30AE 30AF30B0 30B130B2 30B330B4 30B530B6
        3099 30B730B8 30B930BA 30BB30BC 30BD30BE 30BF30C0 30C130C2 30C430C5 30C630C7 30C830C9 30CF30D0 30D230D3 30D530D6 30D830D9 30DB30DC
        3099 30A630F4 30EF30F7 30F030F8 30F130F9 30F230FA 30FD30FE
        309A 306F3071 30723074 30753077 3078307A 307B307D 30CF30D1 30D230D4 30D530D7 30D830DA 30DB30DD
        """;

    private static readonly FrozenDictionary<char, char> Plain = ReadAccentedLetters( );

    private static readonly FrozenDictionary<(char Base, char Mark), char> Joining = ReadJoiningMarks( );

    /// <summary>The letter without its accents, or the character itself.</summary>
    internal static char WithoutAccents( char character )
    {
        return character < LocalNames.FirstAccented ? character : Plain.GetValueOrDefault( character, character );
    }

    /// <summary>
    /// What the character before becomes when this one belongs to it: itself where an accent is dropped, or the character both make. Null when this
    /// character stands on its own.
    /// </summary>
    internal static char? Joined( char before, char character )
    {
        if ( character < LocalNames.FirstMark )
        {
            return null;
        }

        var category = CharUnicodeInfo.GetUnicodeCategory( character );
        if ( category is UnicodeCategory.NonSpacingMark && HasOptionalAccents( before ) )
        {
            return before;
        }

        if ( category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark )
        {
            return Joining.TryGetValue( (before, character), out var joined ) ? joined : null;
        }

        return JoinedHangul( before, character );
    }

    /// <summary>Whether a mark on the letter is an accent people leave out when they search. In other scripts a mark can make another word.</summary>
    private static bool HasOptionalAccents( char letter )
    {
        var script = letter is <= LocalNames.LastLatin or
            >= LocalNames.FirstGreek and <= LocalNames.LastCyrillic or
            >= LocalNames.FirstLatinAdditional and <= LocalNames.LastGreekExtended;

        return script && char.IsLetter( letter );
    }

    /// <summary>A Hangul syllable from its parts, by the arithmetic the Unicode standard defines for them.</summary>
    private static char? JoinedHangul( char before, char character )
    {
        if ( before is >= LocalNames.FirstLead and <= LocalNames.LastLead && character is >= LocalNames.FirstVowel and <= LocalNames.LastVowel )
        {
            var syllable = (before - LocalNames.FirstLead) * LocalNames.HangulVowels + (character - LocalNames.FirstVowel);

            return ( char ) (LocalNames.FirstSyllable + syllable * LocalNames.HangulTails);
        }

        var isOpenSyllable = before is >= LocalNames.FirstSyllable and <= LocalNames.LastSyllable &&
                             (before - LocalNames.FirstSyllable) % LocalNames.HangulTails == 0;

        if ( isOpenSyllable && character is > LocalNames.BeforeFirstTail and <= LocalNames.LastTail )
        {
            return ( char ) (before + (character - LocalNames.BeforeFirstTail));
        }

        return null;
    }

    private static FrozenDictionary<char, char> ReadAccentedLetters( )
    {
        var plain = new Dictionary<char, char>( );
        foreach ( var line in AccentedLetters.AsSpan( ).EnumerateLines( ) )
        {
            foreach ( var accented in line[2..] )
            {
                plain.Add( accented, line[0] );
            }
        }

        return plain.ToFrozenDictionary( );
    }

    private static FrozenDictionary<(char Base, char Mark), char> ReadJoiningMarks( )
    {
        var joining = new Dictionary<(char Base, char Mark), char>( );
        foreach ( var line in JoiningMarks.Split( '\n' ) )
        {
            var fields = line.Split( ' ' );
            var mark = Character( fields[0] );
            foreach ( var pair in fields.AsSpan( 1 ) )
            {
                joining.Add( (Character( pair.AsSpan( 0, LocalNames.HexDigits ) ), mark), Character( pair.AsSpan( LocalNames.HexDigits ) ) );
            }
        }

        return joining.ToFrozenDictionary( );
    }

    private static char Character( ReadOnlySpan<char> hexadecimal ) =>
        ( char ) ushort.Parse( hexadecimal, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture );
}

file static class LocalNames
{
    internal const char FirstAccented = '\u00C0';

    internal const char LastLatin = '\u02AF';

    internal const char FirstMark = '\u0300';

    internal const char FirstGreek = '\u0370';

    internal const char LastCyrillic = '\u052F';

    internal const char FirstLatinAdditional = '\u1E00';

    internal const char LastGreekExtended = '\u1FFF';

    internal const char FirstLead = '\u1100';

    internal const char LastLead = '\u1112';

    internal const char FirstVowel = '\u1161';

    internal const char LastVowel = '\u1175';

    internal const char BeforeFirstTail = '\u11A7';

    internal const char LastTail = '\u11C2';

    internal const char FirstSyllable = '\uAC00';

    internal const char LastSyllable = '\uD7A3';

    internal const int HangulVowels = 21;

    /// <summary>The endings of a syllable, with none as the first.</summary>
    internal const int HangulTails = 28;

    internal const int HexDigits = 4;
}
