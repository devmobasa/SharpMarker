using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseFindText : FindText
{
    private readonly string _count;

    public SimplifiedChineseFindText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _count = transform( "{0}/{1}" );
        Placeholder = transform( "查找文本…" );
        NoMatches = transform( "无匹配项" );
        Searching = transform( "正在搜索…" );
        ThisPage = transform( "当前页" );
        AllBoards = transform( "所有画板" );
        Previous = transform( "上一个匹配项 · Shift+Enter" );
        Next = transform( "下一个匹配项 · Enter" );
        Close = transform( "关闭 · Escape" );
    }

    public override string MatchCount( int current, int total ) => string.Format( CultureInfo.InvariantCulture, _count, current, total );

    public override string Placeholder { get; }

    public override string NoMatches { get; }

    public override string Searching { get; }

    public override string ThisPage { get; }

    public override string AllBoards { get; }

    public override string Previous { get; }

    public override string Next { get; }

    public override string Close { get; }
}
