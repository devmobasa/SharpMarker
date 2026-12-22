using System.Collections.Immutable;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Notices;

public enum DecisionKind
{
    UnfinishedRecording, RecoveryCopies, DamagedCopies, Configuration, SettingsWrite, SessionSave, SessionStorage, SessionBackup, SessionUnopened,
    MissingImages, ShapesOverLimit, StyleLibrary, InterfaceFont, RestoredDrawings, ScreenQuestion
}

internal enum DecisionRole
{
    Primary, Secondary, Destructive
}

internal sealed record DecisionAction( string Name, string Label, DecisionRole Role, Func<Outcome> Run,
    string? Confirmation = null, bool Answers = true, bool Undoable = false );

/// <summary>The condition identity is opaque. Its facts and actions are supplied by the condition's owner.</summary>
internal sealed record Decision
{
    private const int MaximumActions = 3;

    internal Decision( DecisionKind kind, string condition, string message, ImmutableArray<DecisionAction> actions )
    {
        if ( !AreActionsValid( actions ) )
        {
            throw new ArgumentException( nameof( actions ) );
        }

        Kind = kind;
        Condition = condition;
        Message = message;
        Actions = actions;
    }

    internal DecisionKind Kind { get; }

    internal string Condition { get; }

    internal string Message { get; }

    internal ImmutableArray<DecisionAction> Actions { get; }

    private static bool AreActionsValid( ImmutableArray<DecisionAction> actions )
    {
        if ( !HasValidActionCount( actions ) || !HasPrimaryFirst( actions ) )
        {
            return false;
        }

        return HasUniqueRoles( actions ) && HasDestructiveConfirmation( actions );
    }

    private static bool HasValidActionCount( ImmutableArray<DecisionAction> actions ) => actions.Length is >= 1 and <= MaximumActions;

    private static bool HasPrimaryFirst( ImmutableArray<DecisionAction> actions ) => actions[0].Role == DecisionRole.Primary;

    private static bool HasDestructiveConfirmation( ImmutableArray<DecisionAction> actions ) =>
        !actions.Any( action => action.Role == DecisionRole.Destructive && !action.Undoable && string.IsNullOrWhiteSpace( action.Confirmation ) );

    private static bool HasUniqueRoles( ImmutableArray<DecisionAction> actions ) => actions
        .Select( action => action.Role )
        .Distinct( )
        .Count( ) == actions.Length;
}

internal static class DecisionKinds
{
    /// <summary>
    /// Whether the condition went wrong and needs fixing, which its card marks as a problem, rather than being something found that waits
    /// for a choice: an unfinished recording, recovery copies or restored drawings.
    /// </summary>
    internal static bool IsProblem( this DecisionKind kind ) => kind is DecisionKind.DamagedCopies or DecisionKind.Configuration
        or DecisionKind.SettingsWrite or DecisionKind.SessionSave or DecisionKind.SessionStorage or DecisionKind.SessionBackup
        or DecisionKind.SessionUnopened or DecisionKind.MissingImages or DecisionKind.ShapesOverLimit or DecisionKind.StyleLibrary
        or DecisionKind.InterfaceFont;
}
