namespace SharpMarker.Interaction.Localization;

/// <summary>Labels shared by the help, command and hidden-toolbar panels.</summary>
public sealed partial class PanelText
{
    public required string Help { get; init; }

    public required string Commands { get; init; }

    public required string ToolbarHidden { get; init; }

    public static PanelText English { get; } = new( )
    {
        Help = "Help",
        ToolbarHidden = "Toolbar hidden",
        Commands = "Commands"
    };

    public static PanelText SimplifiedChinese { get; } = new( )
    {
        Help = "帮助",
        ToolbarHidden = "工具栏已隐藏",
        Commands = "命令"
    };
}
