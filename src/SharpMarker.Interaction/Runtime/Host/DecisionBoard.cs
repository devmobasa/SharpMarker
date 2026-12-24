using SharpMarker.Config;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Conditions retain their place while chrome is hidden. Only Change writes a condition's lifecycle.</summary>
internal sealed partial class DecisionBoard( InteractionRuntime owner )
{
    private readonly List<Entry> _entries = [];

    private RecordingFacts? _recordings;

    private RecoveryCondition? _recoveries;

    private UiText _text = owner.UiText;

    internal Entry? Current
    {
        get
        {
            foreach ( var entry in _entries )
            {
                if ( entry.State is DecisionShowing or DecisionConfirming )
                {
                    return entry;
                }
            }

            return null;
        }
    }

    internal int Count => CountEntries( deferred: false );

    internal int Waiting => CountEntries( deferred: true );

    private int CountEntries( bool deferred )
    {
        var count = 0;
        foreach ( var entry in _entries )
        {
            if ( IsCounted( entry, deferred ) )
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsCounted( Entry entry, bool deferred )
    {
        if ( deferred )
        {
            return entry.State is DecisionDeferred;
        }

        return entry.State is not DecisionGone;
    }

    internal string? RecordingCondition => _recordings?.Condition;

    private bool CanShow => owner.State.Viewport.Size.Width >= LocalNames.MinimumWidth && owner.State.Viewport.Size.Height >= LocalNames.MinimumHeight;

    internal bool CanShowQuestion => CanShow && DecisionCardSurface.QuestionFits( new( owner.State, owner, owner.ChromeLayout ) );

    internal bool ShowsQuestionDisclosure =>
        owner.State.Surfaces.Find<DecisionCardSurface>( ) is { Entry.Value.Kind: DecisionKind.ScreenQuestion } && CanShowQuestion;

    internal void RecordingFound( RecordingFacts? facts )
    {
        _recordings = facts;
        owner.State.UnfinishedRecording = facts is { Count: > 0 };
        if ( facts is not { Count: > 0 } )
        {
            Remove( DecisionKind.UnfinishedRecording );

            return;
        }

        Offer( RecordingDecision( facts ) );
        if ( !CanShow )
        {
            TellRecordingFallback( );
        }
    }

    private void TellRecordingFallback( )
    {
        var command = owner.Commands.Get( CommandNames.OpenCommandPalette );
        var key = owner.Commands
            .Bindings( command.Id )
            .Select( binding => binding.Display )
            .FirstOrDefault( );
        var text = owner.UiText.Decisions.Fallback( key );
        owner.State.Notices.Tell( text );
    }

    private Decision RecordingDecision( RecordingFacts facts )
    {
        var text = owner.UiText.Decisions;
        DecisionAction recover = new( CommandNames.RecoverRecording, text.Recover, DecisionRole.Primary,
            ( ) => owner.Execute( CommandNames.RecoverRecording ) );
        DecisionAction discard = new( CommandNames.DiscardRecording, text.Discard, DecisionRole.Destructive,
            owner.Recording.DeleteRecording, text.ConfirmRecording( facts ) );

        return new( DecisionKind.UnfinishedRecording, facts.Condition, text.Recording( facts ), [recover, discard] );
    }

    internal void RecoveriesFound( int count, string? condition = null )
    {
        if ( count <= 0 )
        {
            _recoveries = null;
            Remove( DecisionKind.RecoveryCopies );

            return;
        }

        var identity = condition ?? count.ToString( System.Globalization.CultureInfo.InvariantCulture );
        _recoveries = new( count, identity );

        Offer( RecoveryDecision( _recoveries ) );
    }

    private Decision RecoveryDecision( RecoveryCondition recoveries )
    {
        var text = owner.UiText.Decisions;
        DecisionAction open = new( CommandNames.OpenSessionPanel, text.OpenSessions, DecisionRole.Primary,
            ( ) => owner.Execute( CommandNames.OpenSessionPanel ) );
        DecisionAction dismiss = new( LocalNames.Dismiss, text.DismissAll, DecisionRole.Secondary, ( ) => Outcome.With( new DismissRecoveries( ) ) );

        return new( DecisionKind.RecoveryCopies, recoveries.Identity, text.Recoveries( recoveries.Count ), [open, dismiss] );
    }

    internal void Offer( Decision decision )
    {
        var entry = _entries.FirstOrDefault( item => item.Value.Kind == decision.Kind );
        if ( entry is null )
        {
            Add( new( decision ) );

            return;
        }

        if ( entry.Value.Condition != decision.Condition )
        {
            _entries.Remove( entry );
            Add( entry );
            Change( entry, new DecisionEvent.Changed( ) );
        }

        entry.Value = decision;
        Change( entry, new DecisionEvent.Found( ) );
    }

    private void Add( Entry entry )
    {
        if ( entry.Value.Kind == DecisionKind.ScreenQuestion )
        {
            _entries.Insert( 0, entry );
        }
        else
        {
            _entries.Add( entry );
        }
    }

    internal void ShowQuestion( ScreenQuestion question ) => Offer( QuestionDecision( question ) );

    private Decision QuestionDecision( ScreenQuestion question )
    {
        var text = owner.UiText.Capture;
        var prompt = question.Question.ReplaceLineEndings( QuestionNames.Space ).Replace( StatusVisual.Separator, QuestionNames.Space );
        var message = string.Concat( prompt, StatusVisual.Separator, text.QuestionInstructions );
        DecisionAction send = new( QuestionNames.Surface, text.QuestionSend, DecisionRole.Primary, question.Send, Answers: false );

        return new( DecisionKind.ScreenQuestion, QuestionNames.Surface, message, [send] );
    }

    internal void Remove( DecisionKind kind )
    {
        ForgetFacts( kind );
        foreach ( var entry in _entries )
        {
            if ( entry.Value.Kind == kind && entry.State is not DecisionGone )
            {
                Change( entry, new DecisionEvent.Removed( ) );

                return;
            }
        }
    }

    private void ForgetFacts( DecisionKind kind )
    {
        _conditions.Remove( kind );
        if ( kind == DecisionKind.MissingImages )
        {
            _missingImages = null;
        }
        else if ( kind == DecisionKind.RestoredDrawings )
        {
            _restoredDrawings = null;
        }
    }

    internal void Opening( )
    {
        foreach ( var entry in _entries )
        {
            Change( entry, new DecisionEvent.Opened( ) );
        }
    }

    internal Outcome Show( )
    {
        foreach ( var entry in _entries )
        {
            Change( entry, new DecisionEvent.Reopened( ) );
        }

        Synchronize( );
        owner.State.Surfaces.Find<DecisionCardSurface>( )?.Focus( );

        return Outcome.Consumed;
    }

    internal Outcome ConfirmRecordingDiscard( )
    {
        var chosen = _entries.FirstOrDefault( entry => entry.Value.Kind == DecisionKind.UnfinishedRecording );
        if ( chosen is not null )
        {
            _entries.Remove( chosen );
            _entries.Insert( 0, chosen );
            Change( chosen, new DecisionEvent.Reopened( ) );
            if ( chosen.State is DecisionShowing )
            {
                var index = Array.FindIndex( chosen.Value.Actions.ToArray( ), action => action.Role == DecisionRole.Destructive );
                if ( index >= 0 )
                {
                    Change( chosen, new DecisionEvent.ConfirmedRequested( index ) );
                }
            }
        }

        return Show( );
    }

    internal void Later( Entry entry )
    {
        if ( entry.Value.Kind == DecisionKind.ScreenQuestion )
        {
            owner.Publisher.Question?.Cancel( );

            return;
        }

        Change( entry, new DecisionEvent.Deferred( owner.State.Config.Overlay.DecisionLater ) );
    }

    internal void Keep( Entry entry ) => Change( entry, new DecisionEvent.Kept( ) );

    internal Outcome Activate( Entry entry, int index )
    {
        if ( entry.State is not (DecisionShowing or DecisionConfirming) || index < 0 || index >= entry.Value.Actions.Length )
        {
            return Outcome.Consumed;
        }

        var action = entry.Value.Actions[index];
        if ( action.Role == DecisionRole.Destructive && !action.Undoable && entry.State is not DecisionConfirming )
        {
            Change( entry, new DecisionEvent.ConfirmedRequested( index ) );

            return Outcome.Consumed;
        }

        if ( action.Answers )
        {
            ForgetFacts( entry.Value.Kind );
            Change( entry, new DecisionEvent.Answered( ) );
        }

        return action.Run( );
    }

    internal void Synchronize( )
    {
        RetireConditions( );
        if ( !ReferenceEquals( _text, owner.UiText ) )
        {
            _text = owner.UiText;
            RefreshText( );
        }

        if ( _entries.Count == 0 )
        {
            return;
        }

        var waiting = Waiting;
        if ( owner.State.Notices.WaitingMessages != waiting )
        {
            owner.State.Notices.WaitingMessages = waiting;
            owner.State.CountChromeChange( );
        }

        var current = Current;
        var surface = owner.State.Surfaces.Find<DecisionCardSurface>( );
        if ( current is null || !CanShow || owner.State.ChromeMode == Commands.ChromeMode.Recording )
        {
            if ( surface is not null )
            {
                owner.State.Surfaces.Remove( surface.Id );
            }

            return;
        }

        if ( surface?.Entry == current )
        {
            if ( owner.Router.ButtonsHeld && owner.Router.Captured != surface.Id )
            {
                surface.Blur( );
            }

            return;
        }

        if ( surface is not null )
        {
            owner.State.Surfaces.Remove( surface.Id );
        }

        owner.State.Surfaces.Push( new DecisionCardSurface( new( owner.State, owner, owner.ChromeLayout ), this, current ) );
    }

    private void RefreshText( )
    {
        foreach ( var entry in _entries )
        {
            if ( entry.State is not DecisionGone )
            {
                entry.Value = RebuildDecision( entry.Value );
            }
        }
    }

    private Decision RebuildDecision( Decision decision ) => decision.Kind switch
    {
        DecisionKind.UnfinishedRecording when _recordings is { } facts => RecordingDecision( facts ),
        DecisionKind.RecoveryCopies when _recoveries is { } recoveries => RecoveryDecision( recoveries ),
        DecisionKind.DamagedCopies => DamagedSessionCopiesSurface.CreateNotice( owner.Sessions ),
        DecisionKind.MissingImages => MissingImagesDecision( ),
        DecisionKind.RestoredDrawings => RestoredDrawingsDecision( ),
        DecisionKind.ScreenQuestion when owner.Publisher.Question is { } question => QuestionDecision( question ),
        _ when _conditions.TryGetValue( decision.Kind, out var condition ) => ConditionDecision( condition.Value ),
        _ => throw new InvalidOperationException( )
    };

    private static void Change( Entry entry, DecisionEvent change ) => entry.State = DecisionState.After( entry.State, change );

    private sealed record RecoveryCondition( int Count, string Identity );

    internal sealed class Entry( Decision value )
    {
        internal Decision Value { get; set; } = value;

        internal DecisionState State { get; set; } = new DecisionShowing( );
    }
}

file static class LocalNames
{
    internal const string Dismiss = "dismiss";

    internal const float MinimumWidth = 180;

    internal const float MinimumHeight = 132;
}
