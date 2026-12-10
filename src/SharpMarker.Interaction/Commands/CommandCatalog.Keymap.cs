using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

public sealed partial class CommandCatalog
{
    private static readonly CommandCategoryId[] HelpOrder =
    [
        CommandCategoryId.Tools, CommandCategoryId.Style, CommandCategoryId.Edit, CommandCategoryId.Input, CommandCategoryId.Present,
        CommandCategoryId.Boards, CommandCategoryId.Zoom, CommandCategoryId.View, CommandCategoryId.Pages, CommandCategoryId.Share,
        CommandCategoryId.Session, CommandCategoryId.Toolbar, CommandCategoryId.App
    ];

    internal static int HelpCategoryOrder( CommandCategoryId category ) =>
        Array.IndexOf( HelpOrder, category ) is var order and >= 0 ? order : HelpOrder.Length;

    /// <summary>Lists overlay bindings in Help group order, including chords that take a different route during a held shape drag.</summary>
    public IEnumerable<IGrouping<CommandCategoryId, KeymapBinding>> Keymap( )
    {
        return KeymapBindings( )
            .GroupBy( row => row.Binding.Commands[0].Specification.CategoryId )
            .OrderBy( group => HelpCategoryOrder( group.Key ) );
    }

    private static KeymapBinding OrdinaryBinding( EffectiveBinding binding, CommandDef exit, bool canvasEscape, bool overriddenDuringDrag )
    {
        if ( canvasEscape )
        {
            var conflicts = binding.Commands
                .Concat( binding.Conflicts )
                .Where( command => command.Id != exit.Id );

            return new( binding with { Commands = [exit], Source = ShortcutSource.Default, Conflicts = [.. conflicts] }, KeymapScope.Canvas );
        }

        return new( binding, overriddenDuringDrag ? KeymapScope.OutsideShapeDrag : KeymapScope.Overlay );
    }
}

public enum KeymapScope
{
    Overlay, TextEditing, ShapeDrag, OutsideShapeDrag, SelectTool, Selection, Canvas
}

public sealed record KeymapBinding( EffectiveBinding Binding, KeymapScope Context )
{
    public KeymapScope ScopeFor( CommandDef command )
    {
        if ( Context is KeymapScope.Canvas or KeymapScope.ShapeDrag )
        {
            return Context;
        }

        if ( Binding.Source is ShortcutSource.Default && command.Specification.TextEditingShortcut )
        {
            return KeymapScope.TextEditing;
        }

        if ( Context is KeymapScope.OutsideShapeDrag )
        {
            return Context;
        }

        if ( CommandAvailability.IsSelectToolCommand( command.Name ) )
        {
            return KeymapScope.SelectTool;
        }

        return command.Specification.NeedsSelection ? KeymapScope.Selection : KeymapScope.Overlay;
    }
}
