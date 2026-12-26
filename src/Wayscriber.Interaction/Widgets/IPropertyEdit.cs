using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Widgets;

/// <summary>
/// What a panel's slider changes while it is dragged, stepped or typed into: previewed as it moves, then kept or given up. The style of the
/// selection or the next drawing is one; the board editor's draft is another.
/// </summary>
public interface IPropertyEdit
{
    bool Preview( string id, PropertyValue value );

    Outcome Commit( );

    void Cancel( );
}
