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

    private enum ValueKind
    {
        None,
        Choices,
        File,
        FreeText
    }

    private readonly record struct ValueSpec( ValueKind Kind, string Choices = "" );

    internal static CompletionShell Parse( string value, string? language ) => value switch
    {
        BashName => CompletionShell.Bash,
        ZshName => CompletionShell.Zsh,
        FishName => CompletionShell.Fish,
        _ => throw new ArgumentException( CliText.For( language ).Captions[CliCaption.InvalidShell] )
    };

    internal static int Print( CompletionShell shell, TextWriter output )
    {
        var options = LaunchOptions
            .OptionNames( )
            .Order( StringComparer.Ordinal )
            .ToArray( );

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

    private static ValueSpec ValueFor( string option ) => LaunchOptions.CanonicalName( option ) switch
    {
        CliOptions.Do or CliOptions.DaemonAction => new( ValueKind.Choices, RemoteCommandValues( ) ),
        CliOptions.Origin => new( ValueKind.Choices, OriginValues( ) ),
        CliOptions.Language => new( ValueKind.Choices, LanguageValues( ) ),
        CliOptions.Completions => new( ValueKind.Choices, $"{BashName} {ZshName} {FishName}" ),
        CliOptions.PrintBinds => new( ValueKind.Choices, $"{ProtocolNames.HyprlandLua} {ProtocolNames.HyprlandConf}" ),
        CliOptions.Mode => new( ValueKind.Choices, $"{SharpMarker.Config.TokenNames.Overlay} {TokenNames.Whiteboard} {TokenNames.Blackboard}" ),
        CliOptions.Config or CliOptions.LogFile or CliOptions.Session => new( ValueKind.File ),
        CliOptions.Ask or CliOptions.Timeout or CliOptions.Lines or CliOptions.RenameSession => new( ValueKind.FreeText ),
        _ => new( ValueKind.None )
    };

    private static string RemoteCommandValues( ) => string.Join( ' ', RemoteCommands
        .Names( )
        .Order( StringComparer.Ordinal ) );

    private static string OriginValues( ) => string.Join( ' ', Enum
        .GetValues<SharpMarker.Interaction.Runtime.Host.ExternalCommandOrigin>( )
        .Select( CliOutput.Token ) );

    private static string LanguageValues( ) => string.Join( ' ', UiLanguages.Interface
        .Select( language => language.Code )
        .Prepend( UiLanguageNames.Automatic ) );

    private static void Bash( TextWriter output, IReadOnlyList<string> options )
    {
        var flags = string.Join( ' ', options );
        var cases = BashCases( options );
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
            {{cases}}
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

    private static string BashCases( IReadOnlyList<string> options )
    {
        var entries = options
            .Select( option => (Option: option, Spec: ValueFor( option )) )
            .ToArray( );

        var lines = new List<string>( );
        foreach ( var group in entries
            .Where( entry => entry.Spec.Kind == ValueKind.Choices )
            .GroupBy( entry => entry.Spec.Choices, StringComparer.Ordinal ) )
        {
            var pattern = string.Join( '|', group.Select( entry => entry.Option ) );
            lines.Add( $"        {pattern}) choices='{group.Key}' ;;" );
        }

        var fileOptions = entries
            .Where( entry => entry.Spec.Kind == ValueKind.File )
            .Select( entry => entry.Option )
            .ToArray( );

        if ( fileOptions.Length > 0 )
        {
            var pattern = string.Join( '|', fileOptions );
            lines.Add( $$"""
                        {{pattern}})
                            compopt -o filenames 2>/dev/null
                            local candidate
                            while IFS= read -r candidate; do
                                COMPREPLY+=("$prefix$candidate")
                            done < <(compgen -f -- "$word")
                            return
                            ;;
                """ );
        }

        var freeTextOptions = entries
            .Where( entry => entry.Spec.Kind == ValueKind.FreeText )
            .Select( entry => entry.Option )
            .ToArray( );

        if ( freeTextOptions.Length > 0 )
        {
            var pattern = string.Join( '|', freeTextOptions );
            lines.Add( $"        {pattern}) return ;;" );
        }

        return string.Join( '\n', lines );
    }

    private static void Zsh( TextWriter output, IReadOnlyList<string> options )
    {
        output.WriteLine( $"#compdef {Launcher}" );
        output.Write( "_arguments" );
        foreach ( var option in options )
        {
            var suffix = ZshArgument( option, ValueFor( option ) );
            output.Write( $" \\\n  '{option}{suffix}'" );
        }

        output.WriteLine( );
    }

    private static string ZshArgument( string option, ValueSpec spec )
    {
        var separator = option.StartsWith( "--", StringComparison.Ordinal ) ? "=" : "";

        return spec.Kind switch
        {
            ValueKind.Choices => $"{separator}:value:({spec.Choices})",
            ValueKind.File => $"{separator}:file:_files",
            ValueKind.FreeText => $"{separator}:value:",
            _ => ""
        };
    }

    private static void Fish( TextWriter output, IReadOnlyList<string> options )
    {
        foreach ( var option in options )
        {
            var spelling = option.StartsWith( "--", StringComparison.Ordinal ) ? $"--long-option {option[2..]}" : $"--short-option {option[1..]}";
            var argument = FishArgument( ValueFor( option ) );
            output.WriteLine( $"complete --command {Launcher} {spelling}{argument}" );
        }
    }

    private static string FishArgument( ValueSpec spec ) => spec.Kind switch
    {
        ValueKind.Choices => $" --require-parameter --no-files --arguments '{spec.Choices}'",
        ValueKind.File => " --require-parameter",
        ValueKind.FreeText => " --require-parameter --no-files",
        _ => ""
    };
}
