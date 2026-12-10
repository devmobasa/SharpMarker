using System.Globalization;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal string? RemoteCommand { get; init; }

    internal string? RemoteValue { get; init; }

    internal ExternalCommandOrigin RemoteOrigin { get; init; }

    internal string? Question { get; init; }

    internal QuestionTarget QuestionTarget { get; init; }

    internal int QuestionTimeout { get; init; } = RemoteQuestionSpec.DefaultTimeoutSeconds;

    internal bool QuestionNow { get; init; }

    private void ValidateQuestionOptions( HashSet<string> seen )
    {
        var crop = seen.Contains( CliOptions.Region ) || seen.Contains( CliOptions.Window );
        if ( Question is null && !crop && !QuestionNow && !seen.Contains( CliOptions.Timeout ) )
        {
            return;
        }

        var text = CliText.For( Language );
        if ( string.IsNullOrWhiteSpace( Question ) ||
             !seen.IsSubsetOf( [CliOptions.Ask, CliOptions.Region, CliOptions.Window, CliOptions.Timeout, CliOptions.Json, CliOptions.Language,
                 CliOptions.Origin, CliOptions.Wait, CliOptions.Now] ) )
        {
            throw new ArgumentException( text.Captions[CliCaption.QuestionOptions] );
        }

        if ( seen.Contains( CliOptions.Region ) && seen.Contains( CliOptions.Window ) )
        {
            throw new ArgumentException( text.Captions[CliCaption.QuestionCrop] );
        }
    }

    private static int ParseQuestionTimeout( string value, string? language )
    {
        if ( int.TryParse( value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds ) &&
             seconds is >= RemoteQuestionSpec.MinimumTimeoutSeconds and <= RemoteQuestionSpec.MaximumTimeoutSeconds )
        {
            return seconds;
        }

        var text = CliText.For( language );
        var message = string.Format( CultureInfo.InvariantCulture, text.Captions[CliCaption.QuestionTimeout],
            RemoteQuestionSpec.MinimumTimeoutSeconds, RemoteQuestionSpec.MaximumTimeoutSeconds );

        throw new ArgumentException( message );
    }

    private LaunchOptions WithRemoteCommand( string name, string[] args, ref int index, string? language )
    {
        var text = CliText.For( language );
        if ( RemoteCommand is not null )
        {
            throw new ArgumentException( text.Captions[CliCaption.RemoteOptions] );
        }

        string? argument = null;
        while ( index + 1 < args.Length && !args[index + 1].StartsWith( '-' ) )
        {
            var next = args[++index];
            if ( argument is not null || !next.StartsWith( CliOptions.CommandValuePrefix, StringComparison.Ordinal ) )
            {
                throw new ArgumentException( text.Captions[CliCaption.RemoteValue] );
            }

            argument = next[CliOptions.CommandValuePrefix.Length..];
        }

        return this with { RemoteCommand = name, RemoteValue = argument };
    }

    private void ValidateRemoteOptions( HashSet<string> seen )
    {
        if ( Question is not null || RemoteCommand is null && !Wait && !seen.Contains( CliOptions.Origin ) )
        {
            return;
        }

        string[] allowed = [CliOptions.Do, CliOptions.DaemonAction, CliOptions.Json, CliOptions.Language, CliOptions.Origin, CliOptions.Wait];
        if ( RemoteCommand is null || !seen.IsSubsetOf( allowed ) )
        {
            throw new ArgumentException( CliText.For( Language ).Captions[CliCaption.RemoteOptions] );
        }
    }

    private static ExternalCommandOrigin ParseRemoteOrigin( string value, string? language )
    {
        foreach ( var origin in Enum.GetValues<ExternalCommandOrigin>( ) )
        {
            if ( value == CliOutput.Token( origin ) )
            {
                return origin;
            }
        }

        throw new ArgumentException( CliText.For( language ).Captions[CliCaption.RemoteOrigin] );
    }
}

internal static partial class CliOptions
{
    internal const string Ask = "--ask";

    internal const string Now = "--now";

    internal const string Region = "--region";

    internal const string Window = "--window";

    internal const string Timeout = "--timeout";

    internal const string Do = "--do";

    internal const string Origin = "--origin";

    internal const string CommandValuePrefix = "value=";
}
