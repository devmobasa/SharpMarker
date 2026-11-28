using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsPage : IQuestion
{
    /// <summary>The event that ends whatever the page asks about.</summary>
    private static readonly KeybindingInteractionEvent Ended = new KeybindingInteractionEvent.Ended( );

    private KeybindingInteraction _interaction = new KeybindingInteraction.Idle( );

    /// <summary>Whether a shortcut is being recorded, which takes every key and the mouse's side buttons before the window sees them.</summary>
    internal bool IsRecording => _interaction.IsRecording;

    /// <summary>Ends what was open first, since that puts its row's chips back, and then puts the recorder in place of this row's chips.</summary>
    private void StartRecording( KeybindingRow row, int? index )
    {
        var held = row.ActivationKey;
        Enter( Ended );
        if ( TopLevel.GetTopLevel( View ) is not { } top )
        {
            return;
        }

        var pill = row.BeginRecording( );
        var callbacks = new RecorderCallbacks( row.SetPreview, chord => Recorded( row, index, chord ), row.SetError, ( ) => Cancelled( row, index ) );
        var recorder = new KeybindingRecorder( top, pill, callbacks, _text.Keybindings );
        Enter( new KeybindingInteractionEvent.RecordingStarted( row, recorder ) );
        recorder.Start( held );
        pill.Focus( );
    }

    /// <summary>A recorded chord: warns first when Hyprland takes it, then applies it as an edit.</summary>
    private void Recorded( KeybindingRow row, int? index, string chord )
    {
        Enter( Ended );
        if ( WarnHyprland( row, [chord], ( ) => ApplyRecorded( row, index, chord ), ( ) => Cancelled( row, index ) ) )
        {
            return;
        }

        ApplyRecorded( row, index, chord );
    }

    private void ApplyRecorded( KeybindingRow row, int? index, string chord )
    {
        var model = Model( );
        var edit = index is { } at ? model.ReplaceAt( row.Command.Id, at, chord ) : model.Add( row.Command.Id, chord );
        Resolve( row, edit );
        if ( !edit.IsPending )
        {
            row.FocusChip( index ?? int.MaxValue );
        }
    }

    private void Cancelled( KeybindingRow row, int? index )
    {
        Enter( Ended );
        row.FocusChip( index ?? int.MaxValue );
    }

    private void RemoveChip( KeybindingRow row, int index )
    {
        Enter( Ended );
        Resolve( row, Model( ).RemoveAt( row.Command.Id, index ) );
        row.FocusChip( index );
    }

    private void ResetRow( KeybindingRow row )
    {
        Enter( Ended );
        Resolve( row, Model( ).Reset( row.Command.Id ) );
    }

    private void KeepRow( KeybindingRow row )
    {
        Enter( Ended );
        var config = Model( ).Config;
        foreach ( var conflict in Model( ).Find( row.Command.Id )?.Conflicts ?? [] )
        {
            config = new KeybindingEditor( config ).KeepHere( row.Command.Id, conflict.Display );
        }

        Apply( config );
    }

    /// <summary>Navigation filters and the unapplied editor, keyed by stable command identity.</summary>
    internal sealed record ViewState( string Search, KeybindingFilter Filter, string? Chord, CommandId? Editing, string? Draft );

    /// <summary>Of what the page asks about, only the text editor's draft is kept: a recording or a panel is not an edit.</summary>
    internal ViewState CaptureViewState( )
    {
        var editing = _interaction as KeybindingInteraction.EditingText;

        return new ViewState( SearchText, _toolbar.Filter, _findChord, editing?.Row.Command.Id, editing?.Editor.Box.Text );
    }

    internal void RestoreViewState( ViewState state )
    {
        _toolbar.RestoreFilter( state.Filter );
        _findChord = state.Chord;
        _toolbar.SetFind( state.Chord );
        Filter( );
        if ( state.Editing is { } id && _rows.FirstOrDefault( row => row.Command.Id == id ) is { } row )
        {
            StartText( row );
            if ( _interaction is KeybindingInteraction.EditingText editing )
            {
                editing.Editor.Box.Text = state.Draft;
            }
        }
    }

    private void StartText( KeybindingRow row )
    {
        Enter( Ended );
        var entry = Model( ).Find( row.Command.Id );
        var editor = new KeybindingTextEditor( row.Suffix, entry?.Displays ?? [],
            chords => TextApplied( row, chords ), ( ) => TextClosed( row ), _text.Keybindings );
        Enter( new KeybindingInteractionEvent.TextOpened( row, editor ) );
        row.ShowInline( editor.View );
        editor.Box.Focus( );
    }

    private void TextApplied( KeybindingRow row, ImmutableArray<string> chords )
    {
        Enter( Ended );
        if ( WarnHyprland( row, chords, ( ) => ApplyText( row, chords ), ( ) => TextClosed( row ) ) )
        {
            return;
        }

        ApplyText( row, chords );
    }

    private void ApplyText( KeybindingRow row, ImmutableArray<string> chords )
    {
        var edit = Model( ).SetChords( row.Command.Id, chords );
        Resolve( row, edit );
        if ( !edit.IsPending )
        {
            row.EditText.Focus( NavigationMethod.Tab );
        }
    }

    private void TextClosed( KeybindingRow row )
    {
        Enter( Ended );
        row.EditText.Focus( NavigationMethod.Tab );
    }

    /// <summary>Applies an edit, or opens the conflict panel under the row when the edit is pending.</summary>
    private void Resolve( KeybindingRow row, KeybindingEdit edit )
    {
        if ( edit.Pending is { } pending )
        {
            ShowConflict( row, pending );

            return;
        }

        if ( !ReferenceEquals( edit.Config, Model( ).Config ) )
        {
            Apply( edit.Config );
        }
    }

    private void ShowConflict( KeybindingRow row, PendingConflict pending )
    {
        var model = Model( );
        var choices = new ConflictChoices( ( ) => Resolved( row, model.ResolveReplace( pending ) ), ( ) => Resolved( row, model.ResolveSwap( pending ) ),
            ( ) => Resolved( row, null ), Reveal );

        var panel = new KeybindingConflictPanel( row.Suffix, pending, choices, _text );
        Enter( new KeybindingInteractionEvent.ConflictShown( row ) );
        row.ShowInline( panel.View );
        panel.Replace.Focus( );
    }

    /// <summary>Closes the conflict panel, applying the chosen configuration unless it is null, and returns focus to the row.</summary>
    private void Resolved( KeybindingRow row, AppConfig? config )
    {
        if ( config is null )
        {
            Enter( Ended );
        }
        else
        {
            Apply( config );
        }

        row.FocusChip( int.MaxValue );
    }

    /// <summary>
    /// The only way to another interaction: ends whatever the page is asking about, then keeps the state <paramref name="change"/> leads to.
    /// Ending stops the recorder, puts the row's chips back, takes away its conflict panel, warning or text editor, takes back the reset
    /// question and hides the suggested shape keys and the Find prompt. Nothing is applied.
    /// </summary>
    private void Enter( KeybindingInteractionEvent change )
    {
        // read before the recorder stops: whether Find still listens decides where a Find press leads
        var next = _interaction.After( change );

        _interaction.ActiveRecorder?.Stop( );
        if ( _interaction.ActiveRow is { } row )
        {
            row.EndRecording( );
            row.ShowInline( null );
        }

        _toolbar.SetFindPrompt( null );
        _toolbar.Withdraw( );
        _suggestions.IsVisible = false;
        _interaction = next;
    }

    /// <summary>Writes a keybinding configuration to the document, changing nothing else in it, and brings the page up to date.</summary>
    private void Apply( AppConfig config )
    {
        if ( !_current( ) )
        {
            return;
        }

        Enter( Ended );
        _document.Update( current => current with { Keybindings = config.Keybindings, KeybindingOrder = config.KeybindingOrder } );
        Sync( );
        _changed( );
    }

    /// <summary>Leaving the page ends whatever it asks about, the reset question and the suggested shape keys among them.</summary>
    private void Detached( ) => Enter( Ended );

    /// <summary>The reset question as one of the window's questions, which Escape and leaving the page take back.</summary>
    bool IQuestion.IsAsking => _interaction is KeybindingInteraction.AskingReset;

    void IQuestion.Withdraw( ) => WithdrawQuestion( );

    /// <summary>Takes back the reset question when it is what the page asks about.</summary>
    private void WithdrawQuestion( )
    {
        if ( _interaction is KeybindingInteraction.AskingReset )
        {
            Enter( Ended );
        }
    }

    /// <summary>Escape anywhere on the page takes back the reset question or the suggested shape keys, whichever the page shows.</summary>
    private void OnEscape( object? sender, KeyEventArgs args )
    {
        if ( args.Key != Key.Escape )
        {
            return;
        }

        if ( _interaction is KeybindingInteraction.AskingReset )
        {
            args.Handled = true;
            WithdrawQuestion( );
        }
        else if ( _interaction is KeybindingInteraction.SuggestingShapeKeys )
        {
            args.Handled = true;
            CloseShapeSuggestions( );
        }
    }
}
