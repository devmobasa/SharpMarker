using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// English labels spell colour, centre and behaviour the British way. A command whose label or toggle label does is also found by the
/// American spelling, such as "color" for "Colour: Red", and by each label word that holds one spelled the American way, punctuation
/// included, such as "color:", so that a query typed as the label was once spelled still matches. They are invariant aliases, which the
/// palette, Help, Settings search and the Keybindings page search in either language and never show, so that no catalogue's keyword bags
/// change.
/// </summary>
public static partial class CommandSpecifications
{
    private static ImmutableArray<CommandSpecification> WithAmericanSpellings( ImmutableArray<CommandSpecification> commands ) =>
        [.. commands.Select( WithAmericanSpelling )];

    private static CommandSpecification WithAmericanSpelling( CommandSpecification command )
    {
        var labels = ShownLabels( command );
        var american = string.Join( ' ', AmericanSpellings( labels ), AmericanLabelWords( labels ) );

        return command with { InvariantAliases = WithWords( command.InvariantAliases, american ) };
    }

    /// <summary>The American spelling of each British spelling <paramref name="labels"/> use, space-separated; empty for none.</summary>
    private static string AmericanSpellings( string labels )
    {
        var american = LocalSpellings
            .BritishToAmerican.Where( spelling => labels.Contains( spelling.British, StringComparison.OrdinalIgnoreCase ) )
            .Select( spelling => spelling.American );

        return string.Join( ' ', american );
    }

    /// <summary>Each word of <paramref name="labels"/> with a British spelling, in lower case and spelled the American way; empty for none.</summary>
    private static string AmericanLabelWords( string labels )
    {
        var american = labels
            .ToLowerInvariant( )
            .Split( default( char[] ), StringSplitOptions.RemoveEmptyEntries )
            .Where( HasBritishSpelling )
            .Select( AmericanWord );

        return string.Join( ' ', american );
    }

    private static bool HasBritishSpelling( string word ) =>
        LocalSpellings.BritishToAmerican.Any( spelling => word.Contains( spelling.British, StringComparison.Ordinal ) );

    /// <summary><paramref name="word"/> with each British spelling in it spelled the American way.</summary>
    private static string AmericanWord( string word )
    {
        var american = word;
        foreach ( var spelling in LocalSpellings.BritishToAmerican )
        {
            american = american.Replace( spelling.British, spelling.American, StringComparison.Ordinal );
        }

        return american;
    }

    private static string ShownLabels( CommandSpecification command )
    {
        if ( command.Toggle is { } toggle )
        {
            return string.Join( ' ', command.Label, toggle.WhileOff, toggle.WhileOn );
        }

        return command.Label;
    }
}

/// <summary>A class of its own, so the table is ready whichever partial file's static initializer builds the commands first.</summary>
file static class LocalSpellings
{
    /// <summary>Each British spelling the labels use, with the American spelling that finds it.</summary>
    internal static readonly (string British, string American)[] BritishToAmerican =
    [
        ("colour", "color"), ("centre", "center"), ("behaviour", "behavior")
    ];
}
