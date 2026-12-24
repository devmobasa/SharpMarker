using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The right-click menu's panes, entries and footer.</summary>
public sealed partial class ContextMenuText
{
    public required string CloseTheContextMenuFirst { get; init; }

    public required string Back { get; init; }

    public required string Off { get; init; }

    public required string PNG { get; init; }

    public required string Footer { get; init; }

    public required string SelectedFormat { get; init; }

    public required string SelectionDetailFormat { get; init; }

    public string Selected( int count ) =>
        string.Format( CultureInfo.InvariantCulture, SelectedFormat, count );

    public string SelectionDetail( string tool, int count ) =>
        string.Format( CultureInfo.InvariantCulture, SelectionDetailFormat, tool, count );

    public static ContextMenuText English { get; } = new( )
    {
        Footer = "↑↓ Choose · Enter Run · Esc Close",
        SelectedFormat = "{0} selected",
        SelectionDetailFormat = "{0} · {1} selected",
        CloseTheContextMenuFirst = "Close the context menu first",
        Back = "Back",
        Off = "Off",
        PNG = "PNG"
    };

    public static ContextMenuText SimplifiedChinese { get; } = new( )
    {
        Footer = "↑↓ 选择 · Enter 执行 · Esc 关闭",
        SelectedFormat = "已选 {0} 项",
        SelectionDetailFormat = "{0} · 已选 {1} 项",
        CloseTheContextMenuFirst = "先关闭右键菜单",
        Back = "返回",
        Off = "关",
        PNG = "PNG"
    };
}
