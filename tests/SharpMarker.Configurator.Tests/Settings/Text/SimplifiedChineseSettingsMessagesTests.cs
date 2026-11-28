using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Recovery text and search messages preserve arguments, counts, key chords and language endonyms.</summary>
public sealed class SimplifiedChineseSettingsMessagesTests
{
    [Fact]
    public void InterfaceKeepsTheGlossaryRecoveryTitleAndReadableEndonyms( )
    {
        var english = new EnglishInterfaceText( );
        var chinese = new SimplifiedChineseInterfaceText( );
        var source = InterfaceValues( english );
        var target = InterfaceValues( chinese );
        Assert.Equal( source.Keys.Order( ), target.Keys.Order( ) );
        foreach ( var (member, value) in source )
        {
            // Endonyms stay readable in either language; the bilingual recovery title puts the current language first.
            if ( member is nameof( InterfaceText.English ) or nameof( InterfaceText.SimplifiedChinese ) )
            {
                Assert.Equal( value, target[member] );
            }
            else
            {
                Assert.NotEqual( value, target[member] );
                Assert.False( string.IsNullOrWhiteSpace( target[member] ) );
            }
        }

        Assert.Equal( "Language / 语言", english.LanguageLabel );
        Assert.Equal( "语言 / Language", chinese.LanguageLabel );
        Assert.Equal( "English", chinese.English );
        Assert.Equal( "简体中文", chinese.SimplifiedChinese );
        Assert.Equal( "自动（跟随系统语言）", chinese.Automatic );
        Assert.Equal( "WAYSCRIBER_LANGUAGE 已设为“zh-CN”，只要该变量仍已设置，保存的选项就不会生效。", chinese.ActiveOverride( UiLanguageNames.SimplifiedChinese ) );
        Assert.Equal( "This Linux integration is unavailable on macOS.", english.MacPreviewUnavailable );
        Assert.Equal( "此 Linux 集成在 macOS 上不可用。", chinese.MacPreviewUnavailable );
        Assert.Contains( "WAYSCRIBER_LANGUAGE", chinese.OverrideExplanation, StringComparison.Ordinal );
        foreach ( var word in new[] { "language", "locale", "english", "chinese", "中文", "语言", "简体中文", "英语", "区域设置" } )
        {
            Assert.Contains( word, chinese.SearchKeywords.Split( ' ' ) );
        }
    }

    [Theory]
    [InlineData( 0, 0, "" )]
    [InlineData( 1, 1, "在 1 个分区中找到 1 项结果" )]
    [InlineData( 1, 2, "在 2 个分区中找到 1 项结果" )]
    [InlineData( 2, 1, "在 1 个分区中找到 2 项结果" )]
    [InlineData( 23, 4, "在 4 个分区中找到 23 项结果" )]
    public void SearchSummaryUsesOneChinesePluralFormAndInvariantCounts( int results, int sections, string expected )
    {
        var english = new EnglishSettingsSearchText( );
        var chinese = new SimplifiedChineseSettingsSearchText( );
        Assert.Equal( expected, chinese.Summary( results, sections ) );
        if ( results > 0 )
        {
            Assert.NotEqual( english.Summary( results, sections ), chinese.Summary( results, sections ) );
        }
    }

    [Fact]
    public void EverySearchMessageTranslatesItsOwnWordsAndPreservesArguments( )
    {
        var english = new EnglishSettingsSearchText( );
        var chinese = new SimplifiedChineseSettingsSearchText( );
        var query = " 中文 & pen ";
        var id = "board-id";
        var chords = ImmutableArray.Create( "Ctrl+K", "Alt+Shift+P" );
        Assert.NotEqual( english.Title, chinese.Title );
        Assert.NotEqual( english.Hint, chinese.Hint );
        Assert.NotEqual( english.TemplateCaption, chinese.TemplateCaption );
        Assert.NotEqual( english.Unbound, chinese.Unbound );
        Assert.Equal( "搜索结果", chinese.Title );
        Assert.Equal( "检查拼写，或尝试使用更少、更短的词。", chinese.Hint );
        Assert.Equal( "画板模板", chinese.TemplateCaption );
        Assert.Equal( "未绑定", chinese.Unbound );
        Assert.Equal( "没有与“ 中文 & pen ”匹配的设置。", chinese.Empty( query ) );
        Assert.NotEqual( english.Empty( query ), chinese.Empty( query ) );
        Assert.Equal( "画板模板 · board-id", chinese.TemplateDescription( id ) );
        Assert.NotEqual( english.TemplateDescription( id ), chinese.TemplateDescription( id ) );
        Assert.Equal( "画笔，绘图", chinese.ResultName( "画笔", "绘图" ) );
        Assert.NotEqual( english.ResultName( "画笔", "绘图" ), chinese.ResultName( "画笔", "绘图" ) );
        Assert.Equal( "Ctrl+K、Alt+Shift+P", chinese.Chords( chords ) );
        Assert.NotEqual( english.Chords( chords ), chinese.Chords( chords ) );
        Assert.Equal( "未绑定", chinese.Chords( [] ) );
        Assert.Equal( "未绑定", chinese.Chords( default ) );
        Assert.Equal( "绘图 · Ctrl+K · 默认 Alt+P", chinese.ChangedCommandDescription( "绘图", "Ctrl+K", "Alt+P" ) );
        Assert.NotEqual( english.ChangedCommandDescription( "绘图", "Ctrl+K", "Alt+P" ),
            chinese.ChangedCommandDescription( "绘图", "Ctrl+K", "Alt+P" ) );

        // These three forms contain only caller-owned text, physical chords, counts and the shared middle-dot separator.
        Assert.Equal( "绘图 · 23", chinese.GroupTitle( "绘图", 23 ) );
        Assert.Equal( english.GroupTitle( "绘图", 23 ), chinese.GroupTitle( "绘图", 23 ) );
        Assert.Equal( "绘图 · Ctrl+K", chinese.CommandDescription( "绘图", "Ctrl+K" ) );
        Assert.Equal( english.CommandDescription( "绘图", "Ctrl+K" ), chinese.CommandDescription( "绘图", "Ctrl+K" ) );
        Assert.Equal( "Ctrl+K", chinese.Chords( ["Ctrl+K"] ) );
        Assert.Equal( english.Chords( ["Ctrl+K"] ), chinese.Chords( ["Ctrl+K"] ) );
        // Zero results intentionally has no summary in either language.
        Assert.Equal( english.Summary( 0, 0 ), chinese.Summary( 0, 0 ) );
    }

    private static Dictionary<string, string> InterfaceValues( InterfaceText text ) => new( StringComparer.Ordinal )
    {
        [nameof( InterfaceText.Title )] = text.Title,
        [nameof( InterfaceText.Description )] = text.Description,
        [nameof( InterfaceText.LanguageLabel )] = text.LanguageLabel,
        [nameof( InterfaceText.LanguageDescription )] = text.LanguageDescription,
        [nameof( InterfaceText.Automatic )] = text.Automatic,
        [nameof( InterfaceText.English )] = text.English,
        [nameof( InterfaceText.SimplifiedChinese )] = text.SimplifiedChinese,
        [nameof( InterfaceText.OverrideExplanation )] = text.OverrideExplanation,
        [nameof( InterfaceText.SearchKeywords )] = text.SearchKeywords,
        [nameof( InterfaceText.MacPreviewUnavailable )] = text.MacPreviewUnavailable,
        [nameof( InterfaceText.ActiveOverride )] = text.ActiveOverride( UiLanguageNames.SimplifiedChinese )
    };
}
