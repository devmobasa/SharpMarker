namespace SharpMarker.Config;

/// <summary>The zoom pill's authored style. A missing colour or family uses the chrome theme.</summary>
public sealed partial record PresentationConfig
{
    public bool ZoomPillOnlyWhenZoomed { get; init; }

    public BadgePosition ZoomPillPosition { get; init; } = BadgePosition.BottomRight;

    public string? ZoomPillFontFamily { get; init; }

    public float ZoomPillFontSize { get; init; } = ZoomPillNames.DefaultFontSize;

    public float ZoomPillPadding { get; init; } = ZoomPillNames.DefaultPadding;

    public string? ZoomPillBackground { get; init; }

    public string? ZoomPillText { get; init; }
}
