using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

internal static class CommandDefinitions
{
    /// <summary>Every specified command with the operation it starts; each catalogue gives them the text of its language.</summary>
    internal static ImmutableArray<CommandDef> All { get; } =
        [.. CommandSpecifications.All.Select( command => new CommandDef( command ) { Operation = OperationCommands.For( command.Name ) } )];
}
