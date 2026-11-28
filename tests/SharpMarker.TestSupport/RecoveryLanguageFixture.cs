using SharpMarker.Config;

namespace SharpMarker.TestSupport;

/// <summary>A catalogue with no recovery words in any translated command field.</summary>
public sealed class RecoveryLanguageFixture : CommandText
{
    public override IReadOnlyDictionary<CommandId, CommandCaption> Entries { get; } = EnglishCommandText.Instance.Entries
        .ToDictionary( pair => pair.Key, _ => new CommandCaption( "陌生标题", "陌生分类", "陌生词汇" ) { Description = "陌生说明" } );
}
