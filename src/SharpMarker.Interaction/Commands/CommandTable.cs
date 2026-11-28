using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// A family of commands whose handler reads a value out of the name, such as the preset slot keys or the colour keys, so they share one
/// handler instead of one row each.
/// </summary>
internal sealed record CommandFamily<TOwner>( Func<string, bool> Takes, Func<TOwner, CommandCall, Outcome> Run );

/// <summary>
/// The commands one handler runs: each by its id, and the families that take a name. It is built once, from rows that name each command as
/// the code spells it elsewhere; finding a command's handler allocates nothing.
/// </summary>
internal sealed class CommandTable<TOwner>
{
    /// <summary>A name that names no command, or one named twice, throws as the table is built.</summary>
    internal CommandTable( IEnumerable<(string Name, Func<TOwner, CommandCall, Outcome> Run)> rows, params CommandFamily<TOwner>[] families )
    {
        var commands = new Dictionary<CommandId, Func<TOwner, CommandCall, Outcome>>( );
        foreach ( var (name, run) in rows )
        {
            commands.Add( CommandSpecifications.ByName[name].Id, run );
        }

        Commands = commands.ToFrozenDictionary( );
        Families = [.. families];
    }

    /// <summary>What each command the table names runs, by its id.</summary>
    internal FrozenDictionary<CommandId, Func<TOwner, CommandCall, Outcome>> Commands { get; }

    /// <summary>The families, asked in order once no row names the command.</summary>
    internal ImmutableArray<CommandFamily<TOwner>> Families { get; }

    /// <summary>Runs the command's row, or else the first family that takes its name; null when neither does.</summary>
    internal Outcome? Run( TOwner owner, CommandCall call )
    {
        if ( Commands.TryGetValue( call.Command.Id, out var run ) )
        {
            return run( owner, call );
        }

        foreach ( var family in Families )
        {
            if ( family.Takes( call.Name ) )
            {
                return family.Run( owner, call );
            }
        }

        return null;
    }
}
