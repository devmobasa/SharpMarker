using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public abstract partial class CommandPanelText
{
    /// <param name="transform">The language's construction-time transform, applied once to each heading.</param>
    /// <param name="resultGroups">The language's heading for each <see cref="PaletteKind"/>.</param>
    private protected CommandPanelText( Func<string, string>? transform, IReadOnlyDictionary<PaletteKind, string> resultGroups,
        IReadOnlyDictionary<TouchHelpKey, string> touch, IReadOnlyDictionary<TextFormattingKey, string> formatting,
        IReadOnlyDictionary<MonitorSwitchTextKey, string> monitors, IReadOnlyDictionary<CanvasPasteTextKey, string> paste,
        IReadOnlyDictionary<MarkdownTextKey, string> markdown, IReadOnlyDictionary<MarkdownExportTextKey, string> markdownExport,
        IReadOnlyDictionary<TextListKey, string> lists )
    {
        transform ??= static value => value;
        ResultGroups = TextTables.Translate( resultGroups, transform );
        MonitorSwitches = Enum.GetValues<MonitorSwitchTextKey>( ).ToFrozenDictionary( key => key, key => transform( monitors[key] ) );
        Formatting = Enum.GetValues<TextFormattingKey>( ).ToFrozenDictionary( key => key, key => transform( formatting[key] ) );
        Paste = Enum.GetValues<CanvasPasteTextKey>( ).ToFrozenDictionary( key => key, key => transform( paste[key] ) );
        Markdown = Enum.GetValues<MarkdownTextKey>( ).ToFrozenDictionary( key => key, key => transform( markdown[key] ) );
        MarkdownExport = Enum.GetValues<MarkdownExportTextKey>( ).ToFrozenDictionary( key => key, key => transform( markdownExport[key] ) );
        Lists = Enum.GetValues<TextListKey>( ).ToFrozenDictionary( key => key, key => transform( lists[key] ) );
        Touch = Enum.GetValues<TouchHelpKey>( ).ToFrozenDictionary( key => key, key => transform( touch[key] ) );
    }


    public abstract string ColourLabel( string name, string hex );

    public abstract string Choose { get; }

    public abstract string ShowSetting { get; }

    /// <summary>The heading of each group of palette results.</summary>
    internal IReadOnlyDictionary<PaletteKind, string> ResultGroups { get; }

    public abstract string AllResults( int count, string group );

    public abstract string NewBoard( string name );

    public abstract string NewSession( string name );

    public abstract string UseColour( string hex );

    public abstract string BoardPage( int board, int page );

    /// <summary>Where a page result lives: its board, and its place among that board's pages.</summary>
    public abstract string PageOnBoard( string board, string page );

    public abstract string ThemeName( UiTheme theme );

    /// <summary>The row of Interface language that follows the desktop.</summary>
    public abstract string AutomaticLanguage { get; }

    /// <summary>The palette's footer as one line, for a panel too narrow for its keycaps and for tests.</summary>
    internal string FooterLine( PaletteFooterParts parts )
    {
        var first = parts.Lead ?? (parts.First is { } hint ? FooterLine( hint ) : null);
        var last = FooterLine( parts.Last );

        return first is null ? last : JoinFooterHints( first, last );
    }

    /// <summary>The palette's footer as keycaps, each action named beside its key.</summary>
    internal KeyHints FooterKeys( PaletteFooterParts parts )
    {
        var last = FooterKey( parts.Last );
        if ( parts.First is { } first )
        {
            return new( parts.Lead, [FooterKey( first ), last] );
        }

        return new( parts.Lead, [last] );
    }

    /// <summary>The action with its key as the footer's one line writes it, such as "Run Enter".</summary>
    private string FooterLine( PaletteHint hint ) => hint switch
    {
        PaletteHint.Run => RunKey,
        PaletteHint.Choose => ChooseKey,
        PaletteHint.Rebind => RebindKey,
        PaletteHint.Back => BackKey,
        PaletteHint.Close => CloseKey,
        _ => ShowSetting
    };

    private KeyHint FooterKey( PaletteHint hint ) => hint switch
    {
        PaletteHint.Run => new( RunAction, FooterKeyNames.Enter ),
        PaletteHint.Choose => new( ChooseAction, FooterKeyNames.Enter ),
        PaletteHint.Rebind => new( RebindAction, FooterKeyNames.CtrlEnter ),
        PaletteHint.Back => new( BackAction, FooterKeyNames.Escape ),
        PaletteHint.Close => new( CloseAction, FooterKeyNames.Escape ),
        _ => new( ShowSettingAction, FooterKeyNames.CtrlComma )
    };
}

/// <summary>The keys as the footer's keycaps show them, the same as its one line writes them.</summary>
file static class FooterKeyNames
{
    internal const string Enter = "Enter";

    internal const string CtrlEnter = "Ctrl+Enter";

    internal const string Escape = "Esc";

    internal const string CtrlComma = "Ctrl+,";
}
