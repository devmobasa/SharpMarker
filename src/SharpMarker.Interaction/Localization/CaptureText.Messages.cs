namespace SharpMarker.Interaction.Localization;

public abstract partial class CaptureText
{
    public abstract string PortalPurpose { get; }

    public abstract string PortalColorPurpose { get; }

    public abstract string PortalRecordingPurpose { get; }

    public abstract string TextLegend { get; }

    public abstract string ImageLegend { get; }

    public abstract string RegionLegend { get; }

    /// <summary>The region legend while the compositor has listed windows, which Space chooses among by key.</summary>
    public abstract string RegionWindowsLegend { get; }

    public abstract string TextWindowsLegend { get; }

    public abstract string ImageWindowsLegend { get; }

    /// <summary>The legend while Space has the picker choose windows.</summary>
    public abstract string WindowLegend { get; }

    public abstract string DrawingsUnavailable { get; }

    public abstract string ImageNotAdded { get; }

    public abstract string RegionHint { get; }
}

public sealed partial class EnglishCaptureText
{
    public override string PortalPurpose { get; }

    public override string PortalColorPurpose { get; }

    public override string PortalRecordingPurpose { get; }

    public override string TextLegend { get; }

    public override string ImageLegend { get; }

    public override string RegionLegend { get; }

    public override string RegionWindowsLegend { get; }

    public override string TextWindowsLegend { get; }

    public override string ImageWindowsLegend { get; }

    public override string WindowLegend { get; }

    public override string DrawingsUnavailable { get; }

    public override string ImageNotAdded { get; }

    public override string RegionHint { get; }
}
