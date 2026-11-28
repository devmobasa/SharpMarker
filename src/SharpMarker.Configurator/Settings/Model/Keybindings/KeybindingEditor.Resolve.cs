using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

internal sealed partial class KeybindingEditor
{
    /// <summary>Applies the edit and takes the conflicting chords from the other commands, which keep their remaining chords.</summary>
    internal AppConfig ResolveReplace( PendingConflict pending )
    {
        var result = pending.Proposed;
        foreach ( var conflict in pending.Conflicts )
        {
            result = Strip( result, conflict.Others, ChordText.Parse( conflict.Display ) );
        }

        return result;
    }

    /// <summary>
    /// Applies a re-recorded chord and gives the command that held it the chord that was replaced, in the same place in its list. When
    /// the conflict is not a swap, it replaces.
    /// </summary>
    internal AppConfig ResolveSwap( PendingConflict pending ) => pending.CanSwap ? Swapped( pending ) : ResolveReplace( pending );

    /// <summary>True when the swap leaves neither the taken chord nor the old one on two commands; also true when there is no swap.</summary>
    private static bool LeavesNoConflict( PendingConflict pending )
    {
        if ( !pending.CanSwap || pending.OldChord is not { } old )
        {
            return true;
        }

        var identities = new[] { pending.Conflicts[0].Display, old }
            .Select( text => ChordText.Parse( text ).Identity )
            .ToArray( );

        return !KeybindingConflicts
            .Find( Swapped( pending ) )
            .Any( group => identities.Contains( group.Identity ) );
    }

    private static AppConfig Swapped( PendingConflict pending )
    {
        var conflict = pending.Conflicts[0];
        var command = CommandSpecifications.ById[conflict.Others[0]];
        var taken = ChordText.Parse( conflict.Display );
        var oldChord = ChordText.Parse( pending.OldChord! );
        var chords = KeybindingConflicts
            .Effective( pending.Proposed, command )
            .Select( text => ChordText.Parse( text ).Identity == taken.Identity ? oldChord.Display : text );

        return WithChords( pending.Proposed, command, WithoutRepeats( [.. chords] ) );
    }
}
