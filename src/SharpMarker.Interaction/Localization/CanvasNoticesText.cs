namespace SharpMarker.Interaction.Localization;

/// <summary>Notices and refusals from editing objects on the canvas.</summary>
public abstract partial class CanvasNoticesText
{

    public abstract string PickARegionOnTheLiveDesktop { get; }

    public abstract string RegionNeedsDirectCapture { get; }


    public abstract string AllDrawingsAreLockedOrInALockedGroup { get; }

    public abstract string SelectOneTextObject { get; }

    public abstract string TheLastObjectActionCannotBeRepeated { get; }

    public abstract string Rotate { get; }

    public abstract string ThisCommandIsNotAvailableInTheOverlay { get; }

    public abstract string TextKeptWaitAMomentBeforeClosing { get; }

    public abstract string Exit { get; }

    public abstract string Requested { get; }
}
