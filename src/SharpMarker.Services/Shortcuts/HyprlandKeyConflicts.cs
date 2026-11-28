using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Services.Shortcuts;

/// <summary>
/// An overlay shortcut Hyprland takes before the overlay sees it: the command, its chord as the configuration spells it, and the bind that
/// takes it. A bind that runs Wayscriber itself is <see cref="Yours"/>: worth showing, never a conflict.
/// </summary>
public sealed record HyprlandTakenKey( CommandId Command, string Chord, HyprlandBind Bind )
{
    public bool Yours => Bind.RunsSharpMarker;

    /// <summary>The chord as people read it, such as "Ctrl+Mouse Back".</summary>
    public string Label => MouseButtonNames.ToLabel( Chord );
}

/// <summary>The binds that take each overlay chord first, in Hyprland's order. Binds that cannot take an overlay chord are left out.</summary>
public sealed class HyprlandKeyMap
{
    private readonly ImmutableDictionary<BindingChord, ImmutableArray<HyprlandBind>> _binds;

    private HyprlandKeyMap( ImmutableDictionary<BindingChord, ImmutableArray<HyprlandBind>> binds ) => _binds = binds;

    public static HyprlandKeyMap Empty { get; } = new( ImmutableDictionary<BindingChord, ImmutableArray<HyprlandBind>>.Empty );

    public bool IsEmpty => _binds.IsEmpty;

    public static HyprlandKeyMap From( IEnumerable<HyprlandBind> binds )
    {
        var map = new Dictionary<BindingChord, ImmutableArray<HyprlandBind>.Builder>( );
        foreach ( var bind in binds.Where( bind => bind.TakesKeyFirst ) )
        {
            if ( !HyprlandChords.TryChord( bind, out var chord ) )
            {
                continue;
            }

            if ( !map.TryGetValue( chord, out var takers ) )
            {
                takers = ImmutableArray.CreateBuilder<HyprlandBind>( );
                map[chord] = takers;
            }

            takers.Add( bind );
        }

        return new( map.ToImmutableDictionary( pair => pair.Key, pair => pair.Value.ToImmutable( ) ) );
    }

    /// <summary>The binds that take <paramref name="chord"/> first, those that run Wayscriber included; empty when Hyprland lets it through.</summary>
    public ImmutableArray<HyprlandBind> Takers( BindingChord chord ) => _binds.GetValueOrDefault( chord, [] );

    /// <summary>The binds that take a chord written in the overlay's syntax; empty when the syntax rejects it.</summary>
    public ImmutableArray<HyprlandBind> Takers( string chord ) => KeybindingSyntax.TryParse( chord, out var parsed, out _ ) ? Takers( parsed.Chord ) : [];
}

/// <summary>Finds the overlay shortcuts Hyprland takes first, for Settings and for diagnostics.</summary>
public static class HyprlandKeyConflicts
{
    /// <summary>
    /// Every effective shortcut of every bindable command, defaults included, that a bind takes first, in the catalogue's order. Binds that
    /// run Wayscriber are included and marked <see cref="HyprlandTakenKey.Yours"/>; count only the others as conflicts.
    /// </summary>
    public static ImmutableArray<HyprlandTakenKey> Find( IEnumerable<HyprlandBind> binds, AppConfig config ) => Find( HyprlandKeyMap.From( binds ), config );

    /// <inheritdoc cref="Find(IEnumerable{HyprlandBind}, AppConfig)"/>
    public static ImmutableArray<HyprlandTakenKey> Find( HyprlandKeyMap map, AppConfig config )
    {
        var taken = ImmutableArray.CreateBuilder<HyprlandTakenKey>( );
        if ( map.IsEmpty )
        {
            return taken.ToImmutable( );
        }

        foreach ( var command in CommandSpecifications.All.Where( command => command.Bindable ) )
        {
            AddTaken( taken, map, command, Effective( config, command ) );
        }

        return taken.ToImmutable( );
    }

    private static void AddTaken( ImmutableArray<HyprlandTakenKey>.Builder taken, HyprlandKeyMap map, CommandSpecification command,
        ImmutableArray<string> chords )
    {
        var seen = new HashSet<BindingChord>( );
        foreach ( var text in chords )
        {
            if ( !KeybindingSyntax.TryParse( text, out var parsed, out _ ) || !seen.Add( parsed.Chord ) )
            {
                continue;
            }

            foreach ( var bind in map.Takers( parsed.Chord ) )
            {
                taken.Add( new HyprlandTakenKey( command.Id, parsed.Display, bind ) );
            }
        }
    }

    /// <summary>The chords a command holds: its entry in the file, or its defaults when the file has none.</summary>
    private static ImmutableArray<string> Effective( AppConfig config, CommandSpecification command ) =>
        config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.DefaultBindings;
}
