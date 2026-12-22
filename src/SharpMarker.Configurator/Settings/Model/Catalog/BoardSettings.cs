using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>One of the Boards page's own settings: its key, and how to read and write it in the boards settings.</summary>
internal sealed record BoardSetting( string Key, Func<BoardsConfig, object?> Read, Func<BoardsConfig, object?, BoardsConfig> Write );

/// <summary>
/// The Boards page's own settings in the page's order: the one list that the page's switches, its count of changed settings, its reset and
/// the search read, so a new board setting is one entry here. Templates are the user's own content and are not among them.
/// </summary>
internal static class BoardSettings
{
    private static readonly BoardsConfig Defaults = new( );

    internal static ImmutableArray<BoardSetting> All { get; } =
    [
        new( BoardKeys.Start, boards => boards.Start, ( boards, value ) => boards with { Start = ( string? ) value } ),
        new( BoardKeys.MaxCount, boards => boards.MaxCount, ( boards, value ) => boards with { MaxCount = ( int ) value! } ),
        new( BoardKeys.PeekDelayMs, boards => boards.PeekDelayMs, ( boards, value ) => boards with { PeekDelayMs = ( int ) value! } ),
        new( BoardKeys.AutoCreate, boards => boards.AutoCreate, ( boards, value ) => boards with { AutoCreate = ( bool ) value! } ),
        new( BoardKeys.PanEnabled, boards => boards.PanEnabled, ( boards, value ) => boards with { PanEnabled = ( bool ) value! } ),
        new( BoardKeys.ShowPanBadge, boards => boards.ShowPanBadge, ( boards, value ) => boards with { ShowPanBadge = ( bool ) value! } )
    ];

    /// <summary>The on/off settings, which the page shows as switches.</summary>
    internal static IEnumerable<BoardSetting> Switches => All.Where( setting => setting.Read( Defaults ) is bool );

    internal static BoardSetting Of( string key ) => All.First( setting => setting.Key == key );

    internal static bool IsModified( string key, BoardsConfig boards ) => IsModified( Of( key ), boards );

    internal static int CountModified( BoardsConfig boards ) => All.Count( setting => IsModified( setting, boards ) );

    /// <summary>Every one of the settings back at its default; the templates stay as they are.</summary>
    internal static BoardsConfig Reset( BoardsConfig boards ) =>
        All.Aggregate( boards, ( reset, setting ) => setting.Write( reset, setting.Read( Defaults ) ) );

    private static bool IsModified( BoardSetting setting, BoardsConfig boards ) => !Equals( setting.Read( boards ), setting.Read( Defaults ) );
}
