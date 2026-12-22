namespace SharpMarker.Interaction.Localization;

/// <summary>Toolbar popups: menu entries, layout choices and footers.</summary>
public abstract partial class PopupText
{
    public abstract System.Collections.Immutable.ImmutableArray<(string Token, string Label)> LayoutSections { get; }

    public abstract string CloseMoreFirst { get; }

    public abstract string Restore { get; }

    public abstract string ShowEveryItemInBuiltInOrder { get; }

    public abstract string EveryItemShownInBuiltInOrder { get; }

    public abstract string MoveEarlier { get; }

    public abstract string MoveLater { get; }

    public abstract string Shapes { get; }

    public abstract string More { get; }

    public abstract string SaveSession { get; }

    public abstract string RestoreSessionAtStart { get; }

    public abstract string Simple { get; }

    public abstract string Regular { get; }

    public abstract string Advanced { get; }

    public abstract string Presets { get; }

    public abstract string QuickColors { get; }

    public abstract string History { get; }

    public abstract string Shortcuts { get; }

    public abstract string Icons { get; }

    public abstract string PresetNotices { get; }

    public abstract string CustomizeItems { get; }

    public abstract string StatusBar { get; }

    public abstract string OverlayHeading { get; }

    public abstract string InputHUD { get; }

    public abstract string ClickHighlights { get; }

    public abstract string PinToolbar { get; }

    public abstract string DimWhenIdle { get; }

    public abstract string RememberToolbar { get; }

    public abstract string ShowAtStart { get; }

    public abstract string SaveCurrentToolHere { get; }

    /// <summary>The toolbar's one preset button while no slot holds anything.</summary>
    public abstract string SaveThisStyle { get; }

    public abstract string Clear { get; }

    public abstract string Overflow { get; }

    public abstract string Style { get; }

    public abstract string Layout { get; }

    public abstract string Customize { get; }

    public abstract string Palette { get; }

    public abstract string Tools { get; }

    public abstract string Canvas { get; }

    public abstract string Session { get; }

    public abstract string Settings { get; }

    public abstract string StatusBarHeading { get; }

    public abstract string Interactive { get; }

    public abstract string ClicksPassThroughWhenOff { get; }

    public abstract string TopLeft { get; }

    public abstract string TopRight { get; }

    public abstract string BottomLeft { get; }

    public abstract string BottomRight { get; }
}
