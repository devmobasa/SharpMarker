using SharpMarker.Config;
using SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions
{
    internal string? CommandName { get; init; }

    internal bool ListCommands { get; init; }

    /// <summary><c>--list-languages</c>: print the interface languages Settings offers; no daemon, profile or configuration.</summary>
    internal bool ListLanguages { get; init; }

    private LaunchOptions WithDaemonAction( string name, string? language )
    {
        var command = DaemonCommands.Resolve( name );
        if ( command is null )
        {
            var names = DaemonCommands.All.Select( entry => entry.Name );

            throw new ArgumentException( CliSuggestions.Describe( language, CliCaption.UnknownCommand, name, name, names ) );
        }

        return WithControl( command.Control ) with { CommandName = command.CommandName };
    }

    /// <summary>A listing prints and exits, so it stands alone: with another action or option it is refused.</summary>
    private void ValidateListings( bool overlayOptions )
    {
        var others = overlayOptions ||
                     Control is not null ||
                     Config is not null ||
                     PrintConfig ||
                     About ||
                     CheckUpdate ||
                     PrintBinds is not null ||
                     Setup is not null;

        if ( ListCommands && (others || ListLanguages) )
        {
            throw new ArgumentException( "--list-commands cannot be combined with other actions or options." );
        }

        if ( ListLanguages && others )
        {
            throw new ArgumentException( "--list-languages cannot be combined with other actions or options." );
        }
    }
}

internal static class CommandListing
{
    internal static int Print( TextWriter output, bool json = false )
    {
        if ( json )
        {
            var entries = DaemonCommands.All
                .Select( command => new CommandListEntry( command.Name, command.Label, command.CommandName, command.WayscriberAlias ) )
                .ToArray( );

            CliOutput.Write( output, new CommandList( entries ), context => context.CommandList );

            return CliExit.Done;
        }

        foreach ( var command in DaemonCommands.All )
        {
            var alias = command.WayscriberAlias ? " (Wayscriber name)" : "";
            output.WriteLine( command.Name + "\t" + command.Label + alias );
        }

        return 0;
    }
}

/// <summary>The interface languages, one per line: the code <c>ui.language</c> takes, a tab, and the name Settings shows for it.</summary>
internal static class LanguageListing
{
    internal static int Print( TextWriter output, bool json = false )
    {
        if ( json )
        {
            var entries = UiLanguages.Interface
                .Select( language => new LanguageListEntry( language.Code, language.Endonym ) )
                .ToArray( );

            CliOutput.Write( output, new LanguageList( entries ), context => context.LanguageList );

            return CliExit.Done;
        }

        foreach ( var language in UiLanguages.Interface )
        {
            output.WriteLine( language.Code + "\t" + language.Endonym );
        }

        return 0;
    }
}

internal sealed record CommandList( CommandListEntry[] Commands )
{
    public int Version => CliOutput.Version;
}

internal sealed record CommandListEntry( string Name, string Label, string? CommandName, bool WayscriberAlias );

internal sealed record LanguageList( LanguageListEntry[] Languages )
{
    public int Version => CliOutput.Version;
}

internal sealed record LanguageListEntry( string Code, string Name );
