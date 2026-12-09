using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Config;

public static partial class CommandSpecifications
{
    private const string NoteKey = "N";

    public static ImmutableArray<DefaultCommandChordGroup> DefaultChordGroups { get; } =
    [
        new( NoteKey, [new( CommandIds.InputQuestionMarkNote ), new( CommandIds.ToolStickyNote )] ),
        new( LocalNames.CtrlC, [new( CommandIds.EditCopy ), new( CommandIds.ShareCaptureClipboardFull )] ),
        new( "Ctrl+B", [new( CommandIds.StyleTextBold ), new( CommandIds.BackgroundToggleBlackboard )] )
    ];

    public static bool SharesDefaultChord( string binding, CommandId first, CommandId second ) =>
        DefaultChordGroups.Any( group => group.Binding == binding && group.Commands.Contains( first ) && group.Commands.Contains( second ) );

    public static ImmutableArray<CommandSpecification> All { get; } = WithAmericanSpellings( WithToggleLabels(
        [
            .. InteractionCommands( ), .. StyleAndSessionCommands( ), .. PresetSlotSpecifications( ),
            .. SmallCommands( ), .. RenderProfileCommands( ), .. PaletteCommands( )
        ] ) );

    /// <summary>Each command by its stable id, for lookups that would otherwise scan <see cref="All"/>.</summary>
    public static FrozenDictionary<CommandId, CommandSpecification> ById { get; } = All.ToFrozenDictionary( command => command.Id );

    /// <summary>Each command by its name, as configuration files and the daemon spell it.</summary>
    public static FrozenDictionary<string, CommandSpecification> ByName { get; } = All.ToFrozenDictionary( command => command.Name, StringComparer.Ordinal );
}

public sealed record DefaultCommandChordGroup( string Binding, ImmutableArray<CommandId> Commands );

file static class LocalNames
{
    internal const string CtrlC = "Ctrl+C";
}
