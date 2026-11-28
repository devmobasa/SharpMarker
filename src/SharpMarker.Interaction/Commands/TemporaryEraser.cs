using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

/// <summary>One temporary tool for held shortcuts and near eraser ends. Only a gap between contacts may change the tool.</summary>
internal sealed class TemporaryEraser( InteractionRuntime owner )
{
    private readonly HashSet<(KeyCode Key, long? Tool)> _keys = [];

    private readonly HashSet<long> _tools = [];

    private readonly Predicate<(KeyCode Key, long? Tool)> _released = hold => !owner.Held.ShortcutHeld( hold.Key, hold.Tool );

    /// <summary>The hold and what it brings back; only <see cref="Change"/> writes it.</summary>
    private EraserHold _hold = EraserHold.None;

    private Session? _savedSource;

    private Session? _savedSnapshot;

    private Tool? _savedTool;

    private bool HasHolders => _keys.Count != 0 || _tools.Count != 0;

    /// <summary>A left press's pre-dispatch reconcile would take over or restore a tool; stale key holders are checked without pruning them.</summary>
    internal bool HasPendingToolChange
    {
        get
        {
            if ( _hold is not RememberedHold || owner.Router.ButtonsHeld )
            {
                return false;
            }

            if ( _tools.Count == 0 && !_keys.Any( hold => owner.Held.ShortcutHeld( hold.Key, hold.Tool ) ) )
            {
                return true;
            }

            return _hold is WaitingHold && !owner.State.PresenterToolLocked;
        }
    }

    private void Change( EraserHoldEvent change ) => _hold = _hold.After( change );

    internal Outcome Hold( KeyCode? key, long? tool )
    {
        if ( key is null )
        {
            return owner.CanvasCommands.ChooseTool( Tool.Eraser );
        }

        Remember( );
        _keys.Add( (key.Value, tool) );

        return Reconcile( );
    }

    /// <summary>Runs outside surface dispatch, so even a modal cannot swallow a release or device loss.</summary>
    internal void Observe( InputEvent input )
    {
        if ( input is KeyEvent { Pressed: false } key )
        {
            _keys.Remove( (key.Key, key.StylusTool) );
        }
        else if ( input is KeyHoldCanceled canceled )
        {
            _keys.Remove( (canceled.Key, null) );
        }

        if ( input is PointerButton { Pressed: false } button && MouseShortcuts.TryKey( button.Button, out var shortcut ) )
        {
            _keys.Remove( (shortcut, button.StylusTool) );
        }

        if ( input is StylusProximity proximity )
        {
            ObserveProximity( proximity );
        }

        if ( input is FocusChanged { Gained: false } )
        {
            _keys.Clear( );
        }

        if ( input is FocusChanged { Pointer: true, Gained: false } )
        {
            _tools.Clear( );
        }

        // Only the mouse's own holds go with it; a keyboard key, a barrel and a near eraser end are still held.
        if ( input is PointerLeft or MouseShortcutsLost )
        {
            _keys.RemoveWhere( hold => MouseShortcuts.IsMouseKey( hold.Key ) );
        }
    }

    private void ObserveProximity( StylusProximity proximity )
    {
        if ( !proximity.Near )
        {
            _tools.Remove( proximity.Tool );
            _keys.RemoveWhere( hold => IsDepartingTool( hold.Key, hold.Tool, proximity.Tool ) );

            return;
        }

        if ( proximity.Eraser && owner.State.Config.Tablet.AutoEraser && !owner.Passthrough.PassingThrough )
        {
            Remember( );
            _tools.Add( proximity.Tool );
        }
    }

    internal static bool IsDepartingTool( KeyCode key, long? source, long departing )
    {
        return source == departing || source is null && key is KeyCode.StylusPrimary or KeyCode.StylusSecondary;
    }

    private void Remember( )
    {
        if ( !HasHolders && _hold is not RememberedHold )
        {
            var before = new RestoreTarget( owner.State.Session.Tools.CurrentTool, owner.State.StickyNoteMode, owner.Canvas.Presentation.Mode );
            Change( new EraserHoldEvent.Held( before ) );
        }
    }

    internal Outcome Reconcile( )
    {
        _keys.RemoveWhere( _released );
        if ( _hold is not RememberedHold || owner.Router.ButtonsHeld )
        {
            return Outcome.Ignored;
        }

        if ( !HasHolders )
        {
            return EndChoice( restore: true );
        }

        // Presenter mode's lock keeps the Laser: a held eraser key or a near eraser end waits, and takes over once the lock ends.
        if ( _hold is ErasingHold || owner.State.PresenterToolLocked )
        {
            return Outcome.Ignored;
        }

        Change( EraserHoldEvent.TakeOver );
        owner.Canvas.Presentation.ClearMode( );

        return owner.CanvasCommands.ChooseTool( Tool.Eraser, temporary: true );
    }

    /// <summary>
    /// A presentation mode that should not come back when the hold ends, as the Laser Presenter mode turned on and takes away as it ends: the
    /// hold then restores no mode instead.
    /// </summary>
    internal void Forget( PresentationMode mode )
    {
        Change( new EraserHoldEvent.Forgot( mode ) );
    }

    /// <summary>A hold that ends is bringing its tool back, which Presenter mode's lock lets through: the eraser was never chosen.</summary>
    internal bool Restoring { get; private set; }

    /// <summary>The presentation mode an eraser that has taken over brings back when its hold ends; null while none has.</summary>
    internal PresentationMode? HeldMode => _hold is ErasingHold erasing ? erasing.Target.Mode : null;

    /// <summary>
    /// The presentation mode a hold brings back when it ends: one that has taken over, or one still held that waits for a contact to end and
    /// then takes over. Null without either, as for a key let go during the contact, which brings nothing back.
    /// </summary>
    internal PresentationMode? ModeAfterHold => (_hold is ErasingHold || HasHolders) && _hold.Before is { } before ? before.Mode : null;

    /// <summary>
    /// A presentation mode to bring back when the hold ends, as the Laser Presenter mode turns on while an eraser is held, whether it has
    /// taken over or waits for a contact to end: the hold goes on and the eraser stays, rather than the mode coming back at once.
    /// </summary>
    internal void RestoreAfter( PresentationMode mode )
    {
        if ( _hold is ErasingHold || HasHolders )
        {
            Change( new EraserHoldEvent.ModeAfter( mode ) );
        }
    }

    /// <summary>Implicit tool choices, such as selecting an object by right-click or paste, also outlast a hold.</summary>
    internal void ObserveToolChange( Tool previous, Tool current )
    {
        if ( _hold is RememberedHold && previous != current && current != Tool.Eraser )
        {
            EndChoice( );
        }
    }

    /// <summary>
    /// A choice suppresses restoration for the remaining holders; presets first recover their real starting mode. A hold that ends before it
    /// took over never changed the tool, but brings back the Laser Presenter mode left with it, which Presenter mode turns on as it always
    /// does, committing open text first.
    /// </summary>
    internal Outcome EndChoice( bool restore = false )
    {
        var held = _hold;
        Change( EraserHoldEvent.End );
        _savedSource = null;
        _savedSnapshot = null;
        _savedTool = null;
        if ( restore && held is WaitingHold { Target.Mode: PresentationMode.Laser } && owner.Canvas.Presentation.Mode != PresentationMode.Laser )
        {
            return owner.Presenter.TurnLaserOn( );
        }

        if ( !restore || held is not ErasingHold { Target: var before } )
        {
            return Outcome.Ignored;
        }

        Restoring = true;
        Outcome result;
        try
        {
            result = owner.CanvasCommands.ChooseTool( before.Tool, note: before.Note, temporary: true );
        }
        finally
        {
            Restoring = false;
        }

        ShowMode( before.Mode );

        return result;
    }

    private void ShowMode( PresentationMode mode )
    {
        owner.Canvas.Presentation.ClearMode( );
        if ( mode != PresentationMode.None )
        {
            owner.Canvas.Presentation.Toggle( mode );
        }
    }

    /// <summary>Saving never records the temporary tool. Repeated observations of an unchanged session return the same snapshot.</summary>
    internal Session PersistenceSnapshot
    {
        get
        {
            var session = owner.State.Session;
            if ( _hold is not ErasingHold { Target: var before } || session.Tools.CurrentTool == before.Tool )
            {
                return session;
            }

            if ( !ReferenceEquals( session, _savedSource ) || _savedTool != before.Tool )
            {
                _savedSource = session;
                _savedTool = before.Tool;
                _savedSnapshot = session with { Tools = session.Tools with { CurrentTool = before.Tool } };
            }

            return _savedSnapshot!;
        }
    }

    /// <summary>A Save as result adopts the stored snapshot while a hold still owns the live tool.</summary>
    internal Session ForRuntime( Session session )
    {
        if ( _hold is ErasingHold )
        {
            return session with { Tools = session.Tools with { CurrentTool = Tool.Eraser } };
        }

        return session;
    }
}
