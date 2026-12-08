using SharpMarker.Config;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal bool ImportWayscriber { get; init; }

    internal bool DryRun { get; init; }

    internal string? Language { get; init; }

    private static string ParseLanguage( string value )
    {
        var language = UiLanguages.CanonicalSetting( value );
        if ( language is null )
        {
            throw new ArgumentException( WayscriberText.For( null ).Caption( WayscriberCaption.InvalidLanguage ) );
        }

        return language;
    }

    internal static string? RequestedLanguage( string[] arguments )
    {
        for ( var index = 0; index < arguments.Length; index++ )
        {
            if ( arguments[index] == CliOptions.Language && index + 1 < arguments.Length )
            {
                return UiLanguages.CanonicalSetting( arguments[index + 1] );
            }

            var prefix = CliOptions.Language + "=";
            if ( arguments[index].StartsWith( prefix, StringComparison.Ordinal ) )
            {
                return UiLanguages.CanonicalSetting( arguments[index][prefix.Length..] );
            }
        }

        return null;
    }

    private void ValidateWayscriber( int optionCount )
    {
        if ( DryRun && !ImportWayscriber )
        {
            throw new ArgumentException( WayscriberText.For( Language ).Caption( WayscriberCaption.DryRunOnly ) );
        }

        var allowed = 1 + (DryRun ? 1 : 0) + (Language is null ? 0 : 1) + (Verbose ? 1 : 0);
        if ( ImportWayscriber && optionCount != allowed )
        {
            throw new ArgumentException( WayscriberText.For( Language ).Caption( WayscriberCaption.ImportOptions ) );
        }

        if ( Session?.EndsWith( ".wayscriber-session", StringComparison.Ordinal ) == true )
        {
            throw new ArgumentException( WayscriberText.For( Language ).Caption( WayscriberCaption.SessionFile ) );
        }
    }
}

internal static partial class CliOptions
{
    internal const string ImportWayscriber = "--import-wayscriber";

    internal const string DryRun = "--dry-run";

    internal const string Language = "--language";

    internal const string RuntimeCapabilities = "--runtime-capabilities";
}
