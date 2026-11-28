namespace SharpMarker.Config;

/// <summary>The contents and authored style of the status pill. Overlay choices remember their own authored seeds.</summary>
public sealed partial record PresentationConfig
{
    public bool ShowStatusSelectionInfo { get; init; } = true;

    public bool ShowStatusBoard { get; init; } = true;

    public bool ShowStatusPage { get; init; } = true;

    public bool ShowStatusColor { get; init; } = true;

    public bool ShowStatusTool { get; init; } = true;

    public bool ShowStatusSize { get; init; } = true;

    public bool ShowStatusContextIndicators { get; init; } = true;

    public bool ShowStatusToolbarHint { get; init; } = true;

    public bool ShowStatusHelp { get; init; } = true;

    public bool ShowStatusAbout { get; init; }

    public bool StatusBarInteractive { get; init; } = true;

    public BadgePosition StatusBarPosition { get; init; } = BadgePosition.BottomLeft;

    public string? StatusBarFontFamily { get; init; }

    public float StatusBarFontSize { get; init; } = StatusBarNames.DefaultFontSize;

    public float StatusBarPadding { get; init; } = StatusBarNames.DefaultPadding;

    public float StatusBarDotRadius { get; init; } = StatusBarNames.DefaultDotRadius;

    public string? StatusBarBackground { get; init; }

    public string? StatusBarText { get; init; }
}

/// <summary>Item identity, shared by configuration, overlay menus and remembered state; ActiveOutput is the multi-monitor setting.</summary>
public enum StatusBarItem
{
    ActiveOutput, SelectionInfo, Board, Page, Color, Tool, Size, ContextIndicators, ToolbarHint, Help, About
}

public sealed record StatusBarOption(
    StatusBarItem Item,
    string Id,
    string Key,
    Func<PresentationConfig, bool> Read,
    Func<PresentationConfig, bool, PresentationConfig> Write );

public static class StatusBarNames
{
    public const string Pane = "status-bar";

    public const string ItemPrefix = "status-item:";

    public const string PositionPrefix = "status-position:";

    public const string InteractiveCommand = "status:interactive";

    public const string InteractiveKey = "statusBarInteractive";

    public const string PositionKey = "statusBarPosition";

    public const string FontFamilyKey = "statusBarFontFamily";

    public const string FontSizeKey = "statusBarFontSize";

    public const string PaddingKey = "statusBarPadding";

    public const string DotRadiusKey = "statusBarDotRadius";

    public const string BackgroundKey = "statusBarBackground";

    public const string TextKey = "statusBarText";

    public const float DefaultFontSize = 13;

    public const float DefaultPadding = 8;

    public const float DefaultDotRadius = 5;

    public static IReadOnlyList<StatusBarOption> Items { get; } = Array.AsReadOnly<StatusBarOption>(
    [
        new( StatusBarItem.ActiveOutput, "active_output", "showActiveOutput", c => c.ShowActiveOutput,
            ( c, value ) => c with { ShowActiveOutput = value } ),
        new( StatusBarItem.SelectionInfo, "selection_info", "showStatusSelectionInfo", c => c.ShowStatusSelectionInfo,
            ( c, value ) => c with { ShowStatusSelectionInfo = value } ),
        new( StatusBarItem.Board, "board", "showStatusBoard", c => c.ShowStatusBoard, ( c, value ) => c with { ShowStatusBoard = value } ),
        new( StatusBarItem.Page, "page", "showStatusPage", c => c.ShowStatusPage, ( c, value ) => c with { ShowStatusPage = value } ),
        new( StatusBarItem.Color, "color", "showStatusColor", c => c.ShowStatusColor, ( c, value ) => c with { ShowStatusColor = value } ),
        new( StatusBarItem.Tool, "tool", "showStatusTool", c => c.ShowStatusTool, ( c, value ) => c with { ShowStatusTool = value } ),
        new( StatusBarItem.Size, "size", "showStatusSize", c => c.ShowStatusSize, ( c, value ) => c with { ShowStatusSize = value } ),
        new( StatusBarItem.ContextIndicators, "context_indicators", "showStatusContextIndicators", c => c.ShowStatusContextIndicators,
            ( c, value ) => c with { ShowStatusContextIndicators = value } ),
        new( StatusBarItem.ToolbarHint, "toolbar_hint", "showStatusToolbarHint", c => c.ShowStatusToolbarHint,
            ( c, value ) => c with { ShowStatusToolbarHint = value } ),
        new( StatusBarItem.Help, "help", "showStatusHelp", c => c.ShowStatusHelp, ( c, value ) => c with { ShowStatusHelp = value } ),
        new( StatusBarItem.About, "about", "showStatusAbout", c => c.ShowStatusAbout, ( c, value ) => c with { ShowStatusAbout = value } )
    ] );

    /// <summary>Wayscriber's style fields preserve finite authored values; layout bounds their effective dimensions to the output.</summary>
    internal static float Finite( float value, float fallback ) => float.IsFinite( value ) ? value : fallback;
}
