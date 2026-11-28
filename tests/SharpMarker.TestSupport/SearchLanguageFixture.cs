using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.TestSupport;

/// <summary>Distinct translated search fields for one real command, including a supplementary Han scalar.</summary>
public sealed class SearchLanguageFixture : CommandText
{
    public SearchLanguageFixture( )
    {
        Entries = EnglishCommandText.Instance.Entries
            .ToImmutableDictionary( )
            .SetItem( new( CommandIds.ToolPen ), new( "选择画笔", "绘图工具", "普通墨迹" ) { Description = "绘制𠀀说明" } );
    }

    public override IReadOnlyDictionary<CommandId, CommandCaption> Entries { get; }
}
