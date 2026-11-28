namespace SharpMarker.Interaction.Localization;

/// <summary>Hints and messages shown while drawing, cropping and typing on the canvas.</summary>
public abstract partial class CanvasText
{
    public abstract string DesktopCaptureDisabledUseSecure { get; }

    public abstract string FinishCroppingWithEnterOrCancelWithEscape { get; }

    public abstract string EditNotCommittedPageUnchanged { get; }

    public abstract string Callout { get; }

    public abstract string WindowTooSmallForTheMenu { get; }

    public abstract string ContextMenuOff { get; }

    public abstract string PolygonHint { get; }
}
