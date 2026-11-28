namespace SharpMarker.Interaction.Names;

internal static class FindNames
{
    internal const string Surface = "find-text";

    internal const int SurfaceStackOrder = 50;

    internal const string Field = "find-text:field";

    internal const string Count = "find-text:count";

    internal const string Previous = "find-text:previous";

    internal const string Next = "find-text:next";

    internal const string Scope = "find-text:scope";

    internal const string Close = "find-text:close";

    internal const string PreviousSymbol = "↑";

    internal const string NextSymbol = "↓";

    internal const string CloseSymbol = "×";

    internal const string Highlight = "find-text:highlight";

    internal const int LargeSessionEntries = 5000;

    internal const int DebounceMs = 80;

    internal const float BarWidth = 640;

    internal const float BarHeight = 44;

    internal const float Margin = 8;

    internal const float ButtonWidth = 32;

    internal const float CountWidth = 96;

    internal const float ScopeWidth = 116;

    internal const float HighlightPadding = 4;
}

internal enum FindControl
{
    Query, Previous, Next, Scope, Close
}
