using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The shortcuts Hyprland takes before the overlay sees them. A bind that runs Wayscriber itself is shown as the command's own and is never
/// counted: the "Taken by Hyprland" filter, its count and the recording warning consider only the other binds.
/// </summary>
internal sealed partial class KeybindingEditor
{
    private readonly ILookup<CommandId, HyprlandTakenKey> _hyprlandKeys;

    /// <summary>The chords Hyprland takes first, as the page last read them.</summary>
    internal HyprlandKeyMap Hyprland { get; }

    /// <summary>The command's effective shortcuts that Hyprland takes first, each with the bind that takes it, Wayscriber's own binds included.</summary>
    internal ImmutableArray<HyprlandTakenKey> HyprlandKeys( CommandId id ) => [.. _hyprlandKeys[id]];

    /// <summary>True when a bind other than Wayscriber's own takes one of the command's shortcuts.</summary>
    internal bool IsTakenByHyprland( CommandId id ) => _hyprlandKeys[id].Any( key => !key.Yours );

    /// <summary>The binds that take <paramref name="chord"/> before the overlay, Wayscriber's own included, for "what this key does".</summary>
    internal ImmutableArray<HyprlandBind> HyprlandTakers( string chord ) => Hyprland.Takers( chord );

    /// <summary>
    /// The chords of <paramref name="chords"/> that the command does not hold yet and that a bind other than Wayscriber's own takes first,
    /// each with the first such bind, so recording one can warn before it is kept.
    /// </summary>
    internal ImmutableArray<HyprlandTakenKey> HyprlandWarnings( CommandId id, IEnumerable<string> chords )
    {
        var held = HeldIdentities( id );
        var warnings = ImmutableArray.CreateBuilder<HyprlandTakenKey>( );
        foreach ( var chord in chords.Select( ChordText.Parse ) )
        {
            if ( !chord.Valid || !held.Add( chord.Identity ) )
            {
                continue;
            }

            if ( OtherTaker( chord.Chord ) is { } bind )
            {
                warnings.Add( new HyprlandTakenKey( id, chord.Display, bind ) );
            }
        }

        return warnings.ToImmutable( );
    }

    /// <summary>The first bind that takes the chord and does not run Wayscriber, or null.</summary>
    private HyprlandBind? OtherTaker( BindingChord chord ) => Hyprland
        .Takers( chord )
        .FirstOrDefault( bind => !bind.RunsSharpMarker );

    private HashSet<string> HeldIdentities( CommandId id ) =>
    [
        .. (Find( id )?.Chords ?? [])
            .Select( text => ChordText.Parse( text ).Identity )
    ];

    private ILookup<CommandId, HyprlandTakenKey> HyprlandKeysByCommand( AppConfig config ) =>
        HyprlandKeyConflicts
            .Find( Hyprland, config )
            .ToLookup( key => key.Command );
}
