using System.Collections.Concurrent;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public sealed partial class CommandPanelText
{
    private const int MaximumFooterHintPairs = 64;

    private readonly ConcurrentDictionary<(string First, string Second), string> _footerHints = new( );

    internal string JoinFooterHints( string first, string second )
    {
        var pair = (first, second);
        if ( _footerHints.TryGetValue( pair, out var footer ) )
        {
            return footer;
        }

        if ( _footerHints.Count >= MaximumFooterHintPairs )
        {
            _footerHints.Clear( );
        }

        return _footerHints.GetOrAdd( pair, static hints => JoinHints( hints.First, hints.Second ) );
    }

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
