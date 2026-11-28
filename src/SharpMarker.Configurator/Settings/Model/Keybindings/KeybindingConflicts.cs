using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>A chord and every bindable command that holds it.</summary>
internal sealed record ConflictGroup( string Identity, BindingChord Chord, string Display, ImmutableArray<CommandId> Holders )
{
    /// <summary>The group's chord and members, so a group that gains or loses a member counts as a different conflict.</summary>
    internal string Key => Identity + ConflictNames.MemberSeparator + string.Join( ConflictNames.MemberSeparator, OrderedHolderIds( ) );

    private IEnumerable<string> OrderedHolderIds( ) =>
        Holders
            .Select( id => id.Value )
            .Order( StringComparer.Ordinal );
}

/// <summary>Finds the chords that more than one command holds, by the rules the overlay applies to its own configuration.</summary>
internal static class KeybindingConflicts
{
    /// <summary>The chords a command holds: its explicit list, or its defaults when the file has no entry for it.</summary>
    internal static ImmutableArray<string> Effective( AppConfig config, CommandSpecification command ) =>
        config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.DefaultBindings;

    /// <summary>
    /// Every chord held by two or more bindable commands, except a default chord the catalogue shares on purpose between commands
    /// that have no entry in the file. Chords the syntax rejects are issues, not conflicts, and are left out.
    /// </summary>
    internal static ImmutableArray<ConflictGroup> Find( AppConfig config )
    {
        var holders = new Dictionary<string, ConflictGroup>( );
        foreach ( var command in CommandSpecifications.All.Where( command => command.Bindable ) )
        {
            Collect( holders, command, Effective( config, command ) );
        }

        return
        [
            .. holders
                .Values.Where( group => group.Holders.Length > 1 )
                .Where( group => !IsIntentional( config, group ) )
        ];
    }

    private static void Collect( Dictionary<string, ConflictGroup> holders, CommandSpecification command, ImmutableArray<string> chords )
    {
        var seen = new HashSet<string>( );
        foreach ( var text in chords )
        {
            var info = ChordText.Parse( text );
            if ( !info.Valid || !seen.Add( info.Identity ) )
            {
                continue;
            }

            if ( holders.TryGetValue( info.Identity, out var group ) )
            {
                holders[info.Identity] = group with { Holders = group.Holders.Add( command.Id ) };
            }
            else
            {
                holders[info.Identity] = new ConflictGroup( info.Identity, info.Chord, info.Display, [command.Id] );
            }
        }
    }

    private static bool IsIntentional( AppConfig config, ConflictGroup group )
    {
        if ( group.Holders.Any( id => config.Keybindings.ContainsKey( id ) ) )
        {
            return false;
        }

        return group.Holders.All( first => group
            .Holders.Where( second => second != first )
            .All( second => CommandSpecifications.SharesDefaultChord( group.Display, first, second ) ) );
    }
}

file static class ConflictNames
{
    internal const string MemberSeparator = ";";
}
