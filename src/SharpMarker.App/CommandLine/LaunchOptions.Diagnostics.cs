using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal const int DefaultLogLines = 50;

    internal bool Logs { get; init; }

    internal int LogLines { get; init; } = DefaultLogLines;

    internal bool FollowLog { get; init; }

    internal bool CheckConfig { get; init; }

    internal bool PrintKeymap { get; init; }

    internal CompletionShell? Completions { get; init; }

    internal string ResolveLogPath( AppPaths paths ) => LogFile ?? paths.Log;

    private static int ParseLogLines( string value, string? language )
    {
        if ( int.TryParse( value, NumberStyles.None, CultureInfo.InvariantCulture, out var count ) && count >= 0 )
        {
            return count;
        }

        throw new ArgumentException( CliText.For( language ).Captions[CliCaption.InvalidLogLines] );
    }

    private void ValidateDiagnosticOptions( HashSet<string> seen )
    {
        if ( Logs && !seen.IsSubsetOf( [CliOptions.Logs, CliOptions.LogFile, CliOptions.Lines, CliOptions.Follow, CliOptions.Language] ) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.LogOptions] );
        }

        if ( !Logs && (FollowLog || seen.Contains( CliOptions.Lines )) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.LogOptions] );
        }

        if ( CheckConfig && !seen.IsSubsetOf( [CliOptions.CheckConfig, CliOptions.Config, CliOptions.Language] ) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.ConfigCheckOptions] );
        }

        if ( PrintKeymap && !seen.IsSubsetOf( [CliOptions.PrintKeymap, CliOptions.Json, CliOptions.Config, CliOptions.Language] ) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.KeymapOptions] );
        }

        if ( Completions is not null && !seen.IsSubsetOf( [CliOptions.Completions, CliOptions.Language] ) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.CompletionOptions] );
        }
    }
}

internal static partial class CliOptions
{
    internal const string Logs = "--logs";

    internal const string Lines = "--lines";

    internal const string LinesShort = "-n";

    internal const string Follow = "--follow";

    internal const string FollowShort = "-f";

    internal const string CheckConfig = "--check-config";

    internal const string PrintKeymap = "--print-keymap";

    internal const string Completions = "--completions";
}
