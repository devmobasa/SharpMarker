namespace SharpMarker.Proofs.Showcases;

internal static class ShowcaseChapters
{
    internal static bool Contains( string name ) => name is ProtocolNames.FindText or ProtocolNames.PaletteSteps or ProtocolNames.Motion or
        ProtocolNames.MarkdownLists or ProtocolNames.RtlText;

    internal static string Title( string name ) => name switch
    {
        ProtocolNames.FindText => "Find text",
        ProtocolNames.PaletteSteps => "Command palette",
        ProtocolNames.RtlText => "Right-to-left text",
        ProtocolNames.MarkdownLists => "Lists and checklists",
        _ => "Motion"
    };

    internal static string Subtitle( string name ) => name switch
    {
        ProtocolNames.FindText => "Ctrl+F finds words on this page or on every board",
        ProtocolNames.PaletteSteps => "Ctrl+K finds commands, boards, pages, colours and more",
        ProtocolNames.RtlText => "Hebrew, Arabic and mixed text share one visual layout",
        ProtocolNames.MarkdownLists => "Type lists, tick tasks and share Markdown",
        _ => "Pages, boards and panels move, so you can follow them"
    };

}
