using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsPage
{
    /// <summary>"Find by shortcut": the next chord pressed filters the rows to the commands that hold it. Pressed while it listens, it stops.</summary>
    private void StartFind( )
    {
        if ( TopLevel.GetTopLevel( View ) is not { } top )
        {
            Enter( Ended );

            return;
        }

        var callbacks = new RecorderCallbacks( _toolbar.SetFindPrompt, Found, _toolbar.SetFindPrompt, ( ) => Enter( Ended ) );
        var recorder = new KeybindingRecorder( top, _toolbar.FindButton, callbacks, _text.Keybindings );
        Enter( new KeybindingInteractionEvent.FindPressed( recorder ) );
        if ( _interaction is KeybindingInteraction.FindingChord )
        {
            recorder.Start( null );
        }
    }

    private void Found( string chord )
    {
        Enter( Ended );
        _findChord = chord;
        _toolbar.SetFind( chord );
        Filter( );
    }

    private void ClearFind( )
    {
        _findChord = null;
        _toolbar.SetFind( null );
        Filter( );
    }

    /// <summary>The first click of a reset action: asks "Reset N shortcuts?" and says what it would take from other commands.</summary>
    private void AskReset( bool all )
    {
        Enter( new KeybindingInteractionEvent.ResetAsked( all ) );
        var edit = ResetEdit( );
        var count = all ? Model( ).Rows.Count( entry => entry.Explicit ) : ShownIds( ).Count;
        var taken = edit.Pending?.Conflicts.Select( conflict => conflict.Label ) ?? [];
        var text = _text.Keybindings.ResetQuestion( count, taken );
        _toolbar.Ask( text );
        Questions.Asked( this, View );
        _toolbar.CancelButton.Focus( );
    }

    /// <summary>The edit the reset question asks about: every shortcut for Reset all, else the rows shown.</summary>
    private KeybindingEdit ResetEdit( )
    {
        if ( _interaction is KeybindingInteraction.AskingReset { All: true } )
        {
            return Model( ).ResetAll( );
        }

        return Model( ).Reset( ShownIds( ) );
    }

    private void ConfirmReset( )
    {
        var model = Model( );
        var edit = ResetEdit( );
        WithdrawQuestion( );
        if ( edit.Pending is { } pending )
        {
            Apply( model.ResolveReplace( pending ) );

            return;
        }

        if ( !ReferenceEquals( edit.Config, model.Config ) )
        {
            Apply( edit.Config );
        }
    }
}
