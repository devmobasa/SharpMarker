using SharpMarker.Config;

namespace SharpMarker.Configurator;

public abstract partial class KeybindingsText
{
    public string Problem( BindingProblem problem ) => problem.Kind switch
    {
        BindingProblemKind.Empty => EmptyBinding,
        BindingProblemKind.NoTokens => NoTokens,
        BindingProblemKind.MultipleKeys => MultipleKeys( problem.Input ),
        BindingProblemKind.PrimaryMouse => PrimaryMouseRefusal,
        BindingProblemKind.UnsupportedKey => UnsupportedKey( problem.Input ),
        BindingProblemKind.NoKey => NoKey( problem.Input ),
        BindingProblemKind.Super => SuperRefusal,
        BindingProblemKind.CannotBind => CannotBind( problem.Input ),
        BindingProblemKind.ShiftedSymbol => ShiftRefusal( problem.Input ),
        _ => throw new ArgumentOutOfRangeException( nameof( problem ) )
    };

    public string Issue( BindingIssue issue, CommandText commands ) => issue.Kind switch
    {
        BindingIssueKind.UnknownCommand => UnknownCommand( issue.Command.Value ),
        BindingIssueKind.UnsupportedBinding => UnsupportedBinding( commands.Entries[issue.Command].Label, issue.Binding ),
        BindingIssueKind.Collision => Collision( issue, commands ),
        _ => throw new ArgumentOutOfRangeException( nameof( issue ) )
    };

    private string Collision( BindingIssue issue, CommandText commands )
    {
        var label = commands.Entries[issue.Command].Label;
        var winner = commands.Entries[issue.Winner!.Value].Label;
        var chord = MouseButtonNames.ToLabel( issue.Binding );
        if ( issue.WinnerExplicit )
        {
            return ExplicitCollision( chord, label, winner );
        }

        return DefaultCollision( chord, label, winner );
    }

    public string ResetQuestion( int count, IEnumerable<string> taken )
    {
        var chords = string.Join( ListSeparator, taken );
        if ( chords.Length > 0 )
        {
            return count == 1 ? ResetOneTaking( count, chords ) : ResetManyTaking( count, chords );
        }

        return count == 1 ? ResetOne( count ) : ResetMany( count );
    }

    public string CommandList( IReadOnlyList<CommandId> ids, CommandText commands )
    {
        var labels = ids.Select( id => commands.Entries[id].Label ).ToArray( );
        if ( labels.Length == 1 )
        {
            return labels[0];
        }

        return ListLast( string.Join( ListSeparator, labels[..^1] ), labels[^1] );
    }
}
