using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class FindText
{
    public required string MatchCountFormat { get; init; }

    public required string Placeholder { get; init; }

    public required string NoMatches { get; init; }

    public required string Searching { get; init; }

    public required string ThisPage { get; init; }

    public required string AllBoards { get; init; }

    public required string Previous { get; init; }

    public required string Next { get; init; }

    public required string Close { get; init; }

    public string MatchCount( int current, int total ) =>
        string.Format( CultureInfo.InvariantCulture, MatchCountFormat, current, total );

    public static FindText English { get; } = new( )
    {
        MatchCountFormat = "{0}/{1}",
        Placeholder = "Find text…",
        NoMatches = "No matches",
        Searching = "Searching…",
        ThisPage = "This page",
        AllBoards = "All boards",
        Previous = "Previous match · Shift+Enter",
        Next = "Next match · Enter",
        Close = "Close · Escape"
    };

    public static FindText SimplifiedChinese { get; } = new( )
    {
        MatchCountFormat = "{0}/{1}",
        Placeholder = "查找文本…",
        NoMatches = "无匹配项",
        Searching = "正在搜索…",
        ThisPage = "当前页",
        AllBoards = "所有画板",
        Previous = "上一个匹配项 · Shift+Enter",
        Next = "下一个匹配项 · Enter",
        Close = "关闭 · Escape"
    };
}
