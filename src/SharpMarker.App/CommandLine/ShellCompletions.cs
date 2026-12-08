using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Services;

namespace SharpMarker.App;

internal enum CompletionShell
{
    Bash, Zsh, Fish
}

internal static class ShellCompletions
{
    private const string BashName = "bash";

    private const string ZshName = "zsh";

    private const string FishName = "fish";

    private const string Launcher = SharpMarker.Config.PathNames.Wayscriber;

    internal static CompletionShell Parse( string value, string? language ) => value switch
    {
        BashName => CompletionShell.Bash,
        ZshName => CompletionShell.Zsh,
        FishName => CompletionShell.Fish,
        _ => throw new ArgumentException( CliText.For( language ).Captions[CliCaption.InvalidShell] )
    };

    internal static int Print( CompletionShell shell, TextWriter output )
    {
        var options = LaunchOptions.OptionNames( ).Order( StringComparer.Ordinal );
        switch ( shell )
        {
            case CompletionShell.Bash:
                Bash( output, options );
                break;
            case CompletionShell.Zsh:
                Zsh( output, options );
                break;
            case CompletionShell.Fish:
                Fish( output, options );
                break;
        }

        return CliExit.Done;
    }

    private static string ValuesFor( string option ) => option switch
    {
        CliOptions.Do or CliOptions.DaemonAction => string.Join( ' ', RemoteCommands.Names( ).Order( StringComparer.Ordinal ) ),
        CliOptions.Origin => string.Join( ' ', Enum.GetValues<SharpMarker.Interaction.Runtime.Host.ExternalCommandOrigin>( ).Select( CliOutput.Token ) ),
        CliOptions.Language => string.Join( ' ', UiLanguages.Interface.Select( language => language.Code ).Prepend( UiLanguageNames.Automatic ) ),
        CliOptions.Completions => $"{BashName} {ZshName} {FishName}",
        _ => ""
    };

    private static void Bash( TextWriter output, IEnumerable<string> options )
    {
        var flags = string.Join( ' ', options );
        var commands = ValuesFor( CliOptions.DaemonAction );
        var languages = ValuesFor( CliOptions.Language );
        var shells = ValuesFor( CliOptions.Completions );
        var origins = ValuesFor( CliOptions.Origin );
        output.WriteLine( $$"""
            _{{Launcher}}() {
                local word=${COMP_WORDS[COMP_CWORD]} before=${COMP_WORDS[COMP_CWORD-1]} prefix=
                COMPREPLY=()
                if [[ $word == --*=* ]]; then
                    before=${word%%=*}
                    prefix=${before}=
                    word=${word#*=}
                elif [[ $before == = ]]; then
                    before=${COMP_WORDS[COMP_CWORD-2]}
                elif [[ $word == = ]]; then
                    word=
                fi
                local choices
                case "$before" in
                    {{CliOptions.Do}}|{{CliOptions.DaemonAction}}) choices='{{commands}}' ;;
                    {{CliOptions.Language}}) choices='{{languages}}' ;;
                    {{CliOptions.Origin}}) choices='{{origins}}' ;;
                    {{CliOptions.Completions}}) choices='{{shells}}' ;;
                    {{CliOptions.Ask}}|{{CliOptions.Timeout}}) return ;;
                    *) choices='{{flags}}' ;;
                esac
                local candidate
                while IFS= read -r candidate; do
                    COMPREPLY+=("$prefix$candidate")
                done < <(compgen -W "$choices" -- "$word")
            }
            complete -F _{{Launcher}} {{Launcher}}
            """ );
    }

    private static void Zsh( TextWriter output, IEnumerable<string> options )
    {
        output.WriteLine( $"#compdef {Launcher}" );
        output.Write( "_arguments" );
        foreach ( var option in options )
        {
            var values = ValuesFor( option );
            var suffix = ZshArgument( option, values );
            output.Write( $" \\\n  '{option}{suffix}'" );
        }

        output.WriteLine( );
    }

    private static string ZshArgument( string option, string values )
    {
        if ( values.Length > 0 )
        {
            return $"=-:value:({values})";
        }

        if ( option is CliOptions.Ask or CliOptions.Timeout )
        {
            return ":value:";
        }

        return LaunchOptions.TakesValue( option ) ? ":value:_files" : "";
    }

    private static void Fish( TextWriter output, IEnumerable<string> options )
    {
        foreach ( var option in options )
        {
            var spelling = option.StartsWith( "--", StringComparison.Ordinal ) ? $"--long-option {option[2..]}" : $"--short-option {option[1..]}";
            var values = ValuesFor( option );
            var argument = FishArgument( option, values );
            output.WriteLine( $"complete --command {Launcher} {spelling}{argument}" );
        }
    }

    private static string FishArgument( string option, string values )
    {
        if ( values.Length > 0 )
        {
            return $" --require-parameter --no-files --arguments '{values}'";
        }

        if ( option is CliOptions.Ask or CliOptions.Timeout )
        {
            return " --require-parameter --no-files";
        }

        return LaunchOptions.TakesValue( option ) ? " --require-parameter" : "";
    }
}
