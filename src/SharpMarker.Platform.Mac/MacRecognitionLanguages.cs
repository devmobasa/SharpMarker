using System.Collections.Immutable;

namespace SharpMarker.Platform.Mac;

internal static class MacRecognitionLanguages
{
    private const char LanguageSeparator = '+';

    internal static bool TryMap( string shared, out ImmutableArray<string> languages )
    {
        languages = [];
        var mapped = ImmutableArray.CreateBuilder<string>( );
        foreach ( var token in shared.Split( LanguageSeparator ) )
        {
            var language = VisionLanguage( token );
            if ( language is null )
            {
                return false;
            }

            if ( !mapped.Contains( language ) )
            {
                mapped.Add( language );
            }
        }

        languages = mapped.ToImmutable( );

        return !languages.IsEmpty;
    }

    internal static bool AreSupported( ImmutableArray<string> requested, ImmutableArray<string> supported ) =>
        requested.All( language => supported.Contains( language, StringComparer.Ordinal ) );

    // The setting stores Tesseract identifiers. This table defines their Vision counterparts; native support is checked separately.
    private static string? VisionLanguage( string token ) => token switch
    {
        "eng" => "en-US",
        "deu" => "de-DE",
        "fra" => "fr-FR",
        "spa" => "es-ES",
        "ita" => "it-IT",
        "por" => "pt-BR",
        "chi_sim" => "zh-Hans",
        "chi_tra" => "zh-Hant",
        "jpn" => "ja-JP",
        "kor" => "ko-KR",
        "rus" => "ru-RU",
        "ukr" => "uk-UA",
        "vie" => "vi-VT",
        "tha" => "th-TH",
        "ara" => "ar-SA",
        "heb" => "he-IL",
        "hin" => "hi-IN",
        "nld" => "nl-NL",
        "swe" => "sv-SE",
        "dan" => "da-DK",
        "nor" => "no-NO",
        "fin" => "fi-FI",
        "pol" => "pl-PL",
        "ces" => "cs-CZ",
        "ron" => "ro-RO",
        "tur" => "tr-TR",
        "ind" => "id-ID",
        "msa" => "ms-MY",
        _ => null
    };
}
