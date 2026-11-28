using System.Collections.Immutable;

namespace SharpMarker.Configurator;

/// <summary>Simplified Chinese Settings search captions and complete result messages.</summary>
public sealed class SimplifiedChineseSettingsSearchText : SettingsSearchText
{
    public override string Title => "搜索结果";

    public override string Hint => "检查拼写，或尝试使用更少、更短的词。";

    public override string Unbound => "未绑定";

    public override string TemplateCaption => "画板模板";

    public override string Empty( string query ) => $"没有与“{query}”匹配的设置。";

    public override string Summary( int results, int sections )
    {
        if ( results == 0 )
        {
            return "";
        }

        return FormattableString.Invariant( $"在 {sections} 个分区中找到 {results} 项结果" );
    }

    public override string GroupTitle( string title, int count ) => FormattableString.Invariant( $"{title} · {count}" );

    public override string ResultName( string label, string section ) => $"{label}，{section}";

    public override string Chords( ImmutableArray<string> chords ) => chords.IsDefaultOrEmpty ? Unbound : string.Join( "、", chords );

    public override string TemplateDescription( string id ) => $"画板模板 · {id}";

    public override string CommandDescription( string category, string chords ) => $"{category} · {chords}";

    public override string ChangedCommandDescription( string category, string chords, string defaults ) => $"{category} · {chords} · 默认 {defaults}";

    public override string AllResults => "全部结果";

    public override string Scopes => "按分区筛选结果";

    public override string BackToResults => "返回搜索结果";

    public override string BackHelp => "返回搜索结果（Alt+Left）。按 Alt+Right 再次打开该结果。";

    public override string ScopeName( string title, int count ) => FormattableString.Invariant( $"{title}，{count} 项结果" );

    public override string ScopeSummary( string title, int count ) => FormattableString.Invariant( $"{title} · {count} 项结果" );
}
