using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

internal sealed partial class KeybindingEditor
{
    /// <summary>Gives a command one more chord. A chord it already has changes nothing, and a chord that is not valid is ignored.</summary>
    internal KeybindingEdit Add( CommandId command, string chord )
    {
        var info = ChordText.Parse( chord );
        if ( !info.Valid || Find( command ) is not { } entry || Holds( entry, info ) )
        {
            return Unchanged( );
        }

        return Propose( entry, [.. entry.Chords, info.Display], null, null );
    }

    /// <summary>Puts a new chord where the command's chord at <paramref name="index"/> was.</summary>
    internal KeybindingEdit ReplaceAt( CommandId command, int index, string chord )
    {
        var info = ChordText.Parse( chord );
        if ( !info.Valid || Find( command ) is not { } entry || index < 0 || index >= entry.Chords.Length )
        {
            return Unchanged( );
        }

        var old = entry.Chords[index];
        if ( ChordText.Parse( old ).Identity == info.Identity )
        {
            return Unchanged( );
        }

        return Propose( entry, WithoutRepeats( entry.Chords.SetItem( index, info.Display ) ), index, old );
    }

    /// <summary>Takes away the command's chord at <paramref name="index"/>. A command with defaults that loses its last chord is left unbound.</summary>
    internal KeybindingEdit RemoveAt( CommandId command, int index )
    {
        if ( Find( command ) is not { } entry || index < 0 || index >= entry.Chords.Length )
        {
            return Unchanged( );
        }

        return Propose( entry, entry.Chords.RemoveAt( index ), null, null );
    }

    /// <summary>Replaces all of a command's chords, as "Edit as text" does. Chords the syntax rejects are left out; parse the text first.</summary>
    internal KeybindingEdit SetChords( CommandId command, IEnumerable<string> chords )
    {
        if ( Find( command ) is not { } entry )
        {
            return Unchanged( );
        }

        var valid = chords
            .Select( ChordText.Parse )
            .Where( info => info.Valid )
            .Select( info => info.Display );

        var proposed = WithoutRepeats( [.. valid] );
        if ( IsSameList( proposed, entry.Chords ) )
        {
            return Unchanged( );
        }

        return Propose( entry, proposed, null, null );
    }

    /// <summary>Gives a command its default chords back and drops its entry from the file.</summary>
    internal KeybindingEdit Reset( CommandId command ) => Reset( [command] );

    /// <summary>Resets each of the commands that has an entry in the file.</summary>
    internal KeybindingEdit Reset( IEnumerable<CommandId> commands )
    {
        var proposed = Config;
        var touched = ImmutableArray.CreateBuilder<CommandId>( );
        foreach ( var entry in commands.Select( Find ).OfType<KeybindingEntry>( ).Where( entry => entry.Explicit ) )
        {
            proposed = WithChords( proposed, entry.Command, entry.Defaults );
            touched.Add( entry.Command.Id );
        }

        if ( touched.Count == 0 )
        {
            return Unchanged( );
        }

        return Check( proposed, touched.ToImmutable( ), null, null );
    }

    /// <summary>Resets every bindable command. Entries for commands that cannot be bound stay, for the Unsupported bindings card.</summary>
    internal KeybindingEdit ResetAll( ) => Reset( Rows.Select( entry => entry.Command.Id ) );

    /// <summary>
    /// Keeps a chord that a file already gives to several commands on this one and takes it from the others, so the file no longer
    /// depends on which of them the overlay reads first.
    /// </summary>
    internal AppConfig KeepHere( CommandId command, string chord )
    {
        var identity = ChordText.Parse( chord ).Identity;
        if ( Find( command ) is not { } entry )
        {
            return Config;
        }

        var conflict = entry.Conflicts.FirstOrDefault( found => ChordText.Parse( found.Display ).Identity == identity );

        return conflict is null ? Config : Strip( Config, conflict.Others, ChordText.Parse( conflict.Display ) );
    }

    private static bool IsSameList( ImmutableArray<string> first, ImmutableArray<string> second ) => first
        .Select( text => ChordText.Parse( text ).Identity )
        .SequenceEqual( second.Select( text => ChordText.Parse( text ).Identity ) );

    private KeybindingEdit Unchanged( ) => new( Config, null );

    private KeybindingEdit Propose( KeybindingEntry entry, IEnumerable<string> chords, int? index, string? old )
    {
        var proposed = WithChords( Config, entry.Command, chords );

        return Check( proposed, [entry.Command.Id], index, old );
    }

    /// <summary>The edit's result, or a pending conflict when the proposed configuration gives a touched command a chord another holds.</summary>
    private KeybindingEdit Check( AppConfig proposed, ImmutableArray<CommandId> touched, int? index, string? old )
    {
        var conflicts = KeybindingConflicts
            .Find( proposed )
            .Where( group => !_known.Contains( group.Key ) && group.Holders.Any( touched.Contains ) )
            .Select( group => new ChordConflict( group.Chord, group.Display, [.. group.Holders.Except( touched )] ) )
            .Where( conflict => !conflict.Others.IsEmpty )
            .ToImmutableArray( );

        if ( conflicts.IsEmpty )
        {
            return new KeybindingEdit( proposed, null );
        }

        var pending = new PendingConflict( touched[0], touched, conflicts, proposed, index, old );

        return new KeybindingEdit( Config, pending with { SwapIsClean = LeavesNoConflict( pending ) } );
    }

    private static bool Holds( KeybindingEntry entry, ChordInfo info ) => entry.Chords.Any( text => ChordText.Parse( text ).Identity == info.Identity );

    private static ImmutableArray<string> WithoutRepeats( ImmutableArray<string> chords ) =>
        [.. chords.DistinctBy( text => ChordText.Parse( text ).Identity )];

    /// <summary>
    /// Sets a command's chords in the file. Chords equal to the defaults remove its entry from the bindings and the order; an empty list
    /// for a command with defaults is written as an explicit empty list, which unbinds it. A command that gains an entry joins the
    /// order after the commands already in it, and the order of the others never changes, so no existing winner changes.
    /// </summary>
    private static AppConfig WithChords( AppConfig config, CommandSpecification command, IEnumerable<string> chords )
    {
        var list = chords.ToImmutableArray( );
        var order = ConfiguredOrder( config );
        if ( ChordText.SameChords( list, command.DefaultBindings ) )
        {
            return config with { Keybindings = config.Keybindings.Remove( command.Id ), KeybindingOrder = order.Remove( command.Id ) };
        }

        var joined = order.Contains( command.Id ) ? order : order.Add( command.Id );

        return config with { Keybindings = config.Keybindings.SetItem( command.Id, list ), KeybindingOrder = joined };
    }

    /// <summary>The order the overlay reads the entries in: the recorded order, then any entry not in it by ID.</summary>
    private static ImmutableArray<CommandId> ConfiguredOrder( AppConfig config ) =>
    [
        .. config
            .KeybindingOrder.Concat( config.Keybindings.Keys.OrderBy( id => id.Value, StringComparer.Ordinal ) )
            .Distinct( )
    ];

    /// <summary>Takes <paramref name="chord"/> from each of the commands that holds it.</summary>
    private static AppConfig Strip( AppConfig config, IEnumerable<CommandId> owners, ChordInfo chord )
    {
        var result = config;
        foreach ( var command in owners.Select( id => CommandSpecifications.ById[id] ) )
        {
            var kept = KeybindingConflicts
                .Effective( result, command )
                .Where( text => ChordText.Parse( text ).Identity != chord.Identity );

            result = WithChords( result, command, kept );
        }

        return result;
    }
}
