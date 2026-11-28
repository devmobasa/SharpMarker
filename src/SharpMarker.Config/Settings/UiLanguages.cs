using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>A host's supplied locale inputs. Reading the environment and platform settings belongs to composition roots.</summary>
public sealed record UiLanguageEnvironment( string? Override = null, string? Language = null, string? All = null,
    string? Messages = null, string? Lang = null, string? PreferredApplicationLanguage = null )
{
    public static UiLanguageEnvironment Read( Func<string, string?> read ) =>
        new( read( UiLanguageNames.Override ), read( "LANGUAGE" ), read( "LC_ALL" ), read( "LC_MESSAGES" ), read( "LANG" ) );
}

/// <summary>The resolved, shipped catalogue identity and an English diagnostic for an ignored override.</summary>
public sealed record UiLanguageResolution( string Language, string? Diagnostic = null );

/// <summary>A shipped interface language: its setting code and the endonym Settings and <c>--list-languages</c> show for it.</summary>
public sealed record UiLanguage( string Code, string Endonym );

/// <summary>Pure locale resolution. Recognised locales and shipped catalogues are deliberately separate sets.</summary>
public static class UiLanguages
{
    /// <summary>The shipped interface languages in the order Settings offers them.</summary>
    public static ImmutableArray<UiLanguage> Interface { get; } =
        [new( UiLanguageNames.English, UiLanguageNames.EnglishEndonym ), new( UiLanguageNames.SimplifiedChinese, UiLanguageNames.SimplifiedChineseEndonym )];

    public static ImmutableArray<string> Shipped { get; } = [.. Interface.Select( language => language.Code )];

    public static string? CanonicalSetting( string? value )
    {
        var setting = value?.Trim( ).ToLowerInvariant( );

        return setting switch
        {
            UiLanguageNames.Automatic => UiLanguageNames.Automatic,
            UiLanguageNames.English => UiLanguageNames.English,
            "zh" or "zh-hans" or "zh_cn" or "zh-cn" => UiLanguageNames.SimplifiedChinese,
            _ => null
        };
    }

    public static UiLanguageResolution Resolve( string? setting, UiLanguageEnvironment environment, IReadOnlyCollection<string>? shipped = null )
    {
        shipped ??= Shipped;
        string? diagnostic = null;
        var selected = CanonicalSetting( setting );
        if ( !string.IsNullOrWhiteSpace( environment.Override ) )
        {
            var overridden = CanonicalSetting( environment.Override );
            if ( overridden is not null )
            {
                selected = overridden;
            }
            else
            {
                diagnostic = "Ignoring invalid WAYSCRIBER_LANGUAGE override.";
            }
        }

        if ( selected != UiLanguageNames.Automatic )
        {
            return new( Available( selected, shipped ), diagnostic );
        }

        foreach ( var candidate in Candidates( environment ) )
        {
            var language = Locale( candidate );
            if ( language is not null && shipped.Contains( language ) )
            {
                return new( language, diagnostic );
            }
        }

        return new( UiLanguageNames.English, diagnostic );
    }

    private static string Available( string? language, IReadOnlyCollection<string> shipped ) =>
        language is not null && shipped.Contains( language ) ? language : UiLanguageNames.English;

    private static IEnumerable<string> Candidates( UiLanguageEnvironment environment )
    {
        foreach ( var candidate in (environment.Language ?? "").Split( ':' ) )
        {
            yield return candidate;
        }

        yield return environment.All ?? "";
        yield return environment.Messages ?? "";
        yield return environment.Lang ?? "";
        yield return environment.PreferredApplicationLanguage ?? "";
    }

    private static string? Locale( string candidate )
    {
        var locale = candidate.Trim( ).Split( '.', '@' )[0].Replace( '_', '-' ).ToLowerInvariant( );
        var parts = locale.Split( '-' );
        if ( locale is "c" or "posix" || parts[0] == UiLanguageNames.English )
        {
            return UiLanguageNames.English;
        }

        if ( parts[0] != "zh" )
        {
            return null;
        }

        if ( parts.Contains( "hant" ) )
        {
            return null;
        }

        if ( parts.Contains( "hans" ) )
        {
            return UiLanguageNames.SimplifiedChinese;
        }

        if ( parts.Any( part => part is "tw" or "hk" or "mo" ) )
        {
            return null;
        }

        return UiLanguageNames.SimplifiedChinese;
    }
}
