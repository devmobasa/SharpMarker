using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal string? RemoteCommand { get; init; }

    internal string? RemoteValue { get; init; }

    internal ExternalCommandOrigin RemoteOrigin { get; init; }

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
        if ( RemoteCommand is null && !Wait && !seen.Contains( CliOptions.Origin ) )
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
    internal const string Do = "--do";

    internal const string Origin = "--origin";

    internal const string CommandValuePrefix = "value=";
}
