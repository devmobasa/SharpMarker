using SharpMarker.Domain;

namespace SharpMarker.Interaction.Boards;

/// <summary>A page to move or copy to a board, as Move to board and Copy to board are given for a page other than the shown one.</summary>
public sealed record PageTransfer( SceneId Page, BoardId Board, SceneId? Anchor = null, bool After = false );

/// <summary>
/// A page to move <paramref name="Places"/> places among its board's pages, as a drag in the boards and pages panel gives Move earlier and
/// Move later, the way to go chosen by the command.
/// </summary>
public sealed record PageShift( SceneId Page, int Places );

/// <summary>A board to move <paramref name="Places"/> places among the boards listed beside it, as a drag in the boards and pages panel gives.</summary>
public sealed record BoardShift( BoardId Board, int Places );
