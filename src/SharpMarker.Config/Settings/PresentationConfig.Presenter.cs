namespace SharpMarker.Config;

/// <summary>What Presenter mode leaves of a toolbar it hides: nothing, or its small Restore chip.</summary>
public enum PresenterToolbar
{
    Hidden, Micro
}

/// <summary>
/// What Presenter mode does to the tool. Keep leaves it as it is. Laser turns the Laser on, the pointer that never draws, as Wayscriber's
/// force-highlight switches to its highlight tool. Laser locked does that and, while presenting, keeps the canvas from drawing: presses
/// show click highlights only and other tools cannot be chosen.
/// </summary>
public enum PresenterToolBehavior
{
    Keep, Laser, LaserLocked
}

/// <summary>
/// Wayscriber's <c>[presenter_mode]</c>: what Presenter mode changes. The defaults are what Presenter mode always did: it hides the toolbar
/// and the status line, hides the tool preview, closes help, turns click highlights on, keeps the tool and says so in a notice.
/// </summary>
public sealed partial record PresentationConfig
{
    /// <summary>Hide the status line, and with it the zoom pill and the floating board badge.</summary>
    public bool PresenterHideStatusBar { get; init; } = true;

    public bool PresenterHideToolbar { get; init; } = true;

    /// <summary>What <see cref="PresenterHideToolbar"/> leaves: no toolbar, or its Restore chip.</summary>
    public PresenterToolbar PresenterToolbarMode { get; init; } = PresenterToolbar.Hidden;

    /// <summary>Hide the pointer's tool preview while presenting, without changing its toolbar preference.</summary>
    public bool PresenterHideToolPreview { get; init; } = true;

    /// <summary>Close Help as Presenter mode starts; other menus and panels close either way.</summary>
    public bool PresenterCloseHelp { get; init; } = true;

    /// <summary>Turn click highlights on while presenting, and off again afterwards unless they were chosen meanwhile.</summary>
    public bool PresenterClickHighlights { get; init; } = true;

    /// <summary>Turn the input HUD on while presenting, and off again afterwards unless it was chosen meanwhile.</summary>
    public bool PresenterInputHud { get; init; }

    public PresenterToolBehavior PresenterToolBehavior { get; init; } = PresenterToolBehavior.Keep;

    /// <summary>Whether entering and leaving Presenter mode say so in a notice.</summary>
    public bool PresenterNotice { get; init; } = true;

    private PresentationConfig WithNormalizedPresenter( ) => this with
    {
        PresenterToolbarMode = Enum.IsDefined( PresenterToolbarMode ) ? PresenterToolbarMode : PresenterToolbar.Hidden,
        PresenterToolBehavior = Enum.IsDefined( PresenterToolBehavior ) ? PresenterToolBehavior : PresenterToolBehavior.Keep
    };
}
