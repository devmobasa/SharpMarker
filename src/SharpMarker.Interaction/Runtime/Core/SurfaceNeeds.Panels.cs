using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The text a panel shows, the clock it animates by, the viewport it fits and the layout engine it measures text with.</summary>
internal interface IPanelBasics
{
    UiText UiText { get; }

    InteractionClock Clock { get; }

    Size2 Size { get; }

    ITextLayoutEngine TextLayout { get; }
}

/// <summary>The commands a panel runs, whether each may run or is checked, and closing a surface.</summary>
internal interface IPanelCommands
{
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

/// <summary>What the state revisions count now, which a retained surface keys what it built on.</summary>
internal interface IStateRevisions
{
    StateRevisions Revisions { get; }
}
