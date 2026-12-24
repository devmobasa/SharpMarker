using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The fonts the overlay knows, the recent ones, the family in use and choosing one.</summary>
internal interface IFontChoice
{
    FontCatalog? Fonts { get; }

    ImmutableArray<string> RecentFonts { get; }

    string FontFamily { get; }

    Outcome ChooseFont( string family );
}

/// <summary>What the context menu's entries and header show besides the commands: the boards, the tool, the selection and the presentation.</summary>
internal interface IMenuContent
{
    BoardId ActiveBoard { get; }

    /// <summary>The boards New board › offers: the built-in ones, then the configured templates.</summary>
    IReadOnlyList<Board> BoardDefinitions { get; }

    string ToolName { get; }

    /// <summary>The root menu header's muted detail: the tool, and the selection when there is one.</summary>
    string MenuDetail { get; }

    PresentationMode Presentation { get; }
}
