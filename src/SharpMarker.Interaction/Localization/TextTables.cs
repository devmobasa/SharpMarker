using System.Collections.Frozen;

namespace SharpMarker.Interaction.Localization;

/// <summary>
/// Builds an area's table from one language's flat table of strings, keyed by the area's language-neutral key list. Each string
/// passes the language's construction-time transform once. Area base classes build their tables here, so a language supplies only
/// strings and a third language adds tables, not structure.
/// </summary>
internal static class TextTables
{
    internal static FrozenDictionary<TKey, string> Translate<TKey>( IReadOnlyDictionary<TKey, string> table, Func<string, string>? transform )
        where TKey : notnull
    {
        transform ??= static value => value;

        return table.ToFrozenDictionary( entry => entry.Key, entry => transform( entry.Value ) );
    }
}
