namespace SharpMarker.Platform.Wayland;

/// <summary>Why the overlay runtime stopped presenting its surface. Only <see cref = "Requested"/> and
/// <see cref = "HiddenAfterFocusLoss"/> are ordinary endings; every other reason is a failed run.</summary>
public enum OverlayExitReason
{
    /// <summary>The overlay is still running.</summary>
    None,

    /// <summary>A command asked the overlay to exit.</summary>
    Requested,

    /// <summary>An xdg-shell overlay that needs focus confirmation lost keyboard focus, so it hides.</summary>
    HiddenAfterFocusLoss,

    /// <summary>An xdg-shell overlay that needs focus confirmation saw no keyboard activation within two seconds.</summary>
    ActivationNotObserved,

    /// <summary>The compositor closed the shell role.</summary>
    ClosedByCompositor,

    /// <summary>The compositor removed the overlay's output.</summary>
    OutputRemoved,

    /// <summary>Twenty handler failures occurred within ten seconds.</summary>
    HandlerFailures,

    /// <summary>The first display buffers could not be allocated.</summary>
    BuffersUnavailable,
}
