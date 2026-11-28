using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The fonts the overlay knows, the recent ones, the family in use and choosing one.</summary>
internal interface IFontChoice
{
    FontCatalog? Fonts { get; }

    ImmutableArray<string> RecentFonts { get; }

    string FontFamily { get; }

    Outcome ChooseFont( string family );
}

/// <summary>A command's keys and changing them, the drag modifiers of the tools, and the notice a refused change told.</summary>
internal interface IShortcutEdits
{
    string? ShortcutRefusal( CommandDef command, KeyEvent key );

    Outcome SetShortcut( CommandDef command, KeyEvent key );

    Outcome AddShortcut( CommandDef command, KeyEvent key );

    Outcome ReplaceShortcut( CommandDef command, KeyChord old, KeyEvent key );

    Outcome RemoveShortcut( CommandDef command, KeyChord chord );

    /// <summary>A command's keys, in the order the palette shows them.</summary>
    ImmutableArray<ParsedChord> ShortcutChords( CommandDef command );

    /// <summary>A command's keys as the palette shows them, or empty with none.</summary>
    string ShortcutKeys( CommandDef command );

    Outcome ChooseToolDrag( CommandDef command, DragModifier modifier );

    DrawingConfig DrawingConfig { get; }

    string? Notice { get; }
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
