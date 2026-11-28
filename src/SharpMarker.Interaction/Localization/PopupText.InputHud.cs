using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public abstract partial class PopupText
{
    public abstract string InputHudSettings { get; }

    public abstract string ClickHighlightSettings { get; }

    public abstract string HudPosition { get; }

    public abstract string Top { get; }

    public abstract string Bottom { get; }

    public abstract string Left { get; }

    public abstract string Center { get; }

    public abstract string Right { get; }

    public abstract string TopCenter { get; }

    public abstract string BottomCenter { get; }

    /// <summary>A place for the input HUD, named in full, as in "Bottom centre".</summary>
    public string HudPlace( InputHudPosition position ) => position switch
    {
        InputHudPosition.TopLeft => TopLeft,
        InputHudPosition.TopCenter => TopCenter,
        InputHudPosition.TopRight => TopRight,
        InputHudPosition.BottomLeft => BottomLeft,
        InputHudPosition.BottomRight => BottomRight,
        _ => BottomCenter
    };
}

public sealed partial class EnglishPopupText
{
    public override string InputHudSettings { get; }

    public override string ClickHighlightSettings { get; }

    public override string HudPosition { get; }

    public override string Top { get; }

    public override string Bottom { get; }

    public override string Left { get; }

    public override string Center { get; }

    public override string Right { get; }

    public override string TopCenter { get; }

    public override string BottomCenter { get; }
}
