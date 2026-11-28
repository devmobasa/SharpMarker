using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The text a panel shows, the clock it animates by, the viewport it fits and the layout engine it measures text with.</summary>
internal interface IPanelBasics
{
    UiText UiText { get; }

    InteractionClock Clock { get; }

    Size2 Size { get; }

    ITextLayoutEngine TextLayout { get; }
}

/// <summary>The commands a panel lists and runs, whether each may run or is checked, and closing a surface.</summary>
internal interface IPanelCommands
{
    CommandCatalog Commands { get; }

    Availability Availability( string name, object? value = null );

    Outcome Execute( string name, Point2? anchor = null, bool fromPalette = false, object? value = null );

    bool IsChecked( string command );

    void Close( SurfaceId id );
}

/// <summary>The area a panel is placed in and the toolbar it keeps clear of.</summary>
internal interface IPanelPlacement
{
    Rect2 FreeArea { get; }

    /// <summary>The free area for presentation chrome, clear of the toolbar where it is drawn while dodging.</summary>
    Rect2 FloatingFreeArea { get; }

    Rect2? DrawnToolbarBounds { get; }
}

/// <summary>The session, the page shown and how many shapes are selected, as a panel's rows read them.</summary>
internal interface IDocumentGlance
{
    Session Session { get; }

    Scene Scene { get; }

    int SelectionCount { get; }
}

/// <summary>What a menu's command rows show: a toggle's label for its state, and what the rows show besides their own input.</summary>
internal interface IMenuRows
{
    /// <summary>A row's label: a toggle's label for its current state, otherwise the command's stable label.</summary>
    string RowLabel( CommandDef command );

    PanelVisualState VisualState { get; }
}

/// <summary>What the state revisions count now, which a retained surface keys what it built on.</summary>
internal interface IStateRevisions
{
    StateRevisions Revisions { get; }
}
