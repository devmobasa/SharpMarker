using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The draft of unsaved edits that Settings writes when it must close without asking, and offers the next time it opens. A draft found at
/// the start is offered until it is restored or discarded, and stays on disk after a restore until the edits are saved or discarded, so a
/// second interruption loses nothing. A failure to write it is reported, never thrown, as nothing else can be done on the way out.
/// </summary>
internal sealed class RecoveryDraft( SettingsSession session )
{
    private SettingsDraftStore? _store;

    private SettingsDraft? _kept;

    /// <summary>Whether the file on disk holds edits this window took over or wrote, which a complete save or a discard then settles.</summary>
    private bool _owned;

    /// <summary>The draft an earlier window left, while the user has not said what to do with it.</summary>
    internal SettingsDraft? Offered { get; private set; }

    /// <summary>Looks for a draft in <paramref name="store"/>, away from the calling thread; until then nothing is kept or offered.</summary>
    internal async Task OpenAsync( SettingsDraftStore store )
    {
        Offered = await Task.Run( store.Load );
        _store = store;
    }

    /// <summary>
    /// Writes what is unsaved now, over an earlier draft. With nothing unsaved there is nothing to keep, and a draft of edits saved since is
    /// removed.
    /// </summary>
    internal void Keep( )
    {
        var draft = new SettingsDraft( session.Document.Unsaved, session.Styles.Unsaved );
        if ( draft is { Config: null, Styles: null } )
        {
            Settle( );

            return;
        }

        if ( _store is null || draft == _kept )
        {
            return;
        }

        var written = _store.Save( draft );
        if ( !written.Success )
        {
            Console.Error.WriteLine( "Settings draft could not be written: " + written.Error );

            return;
        }

        _kept = draft;
        _owned = true;
    }

    /// <summary>Puts the offered edits back into the documents, which the caller has found clean; says whether either took them.</summary>
    internal async Task<bool> RestoreAsync( )
    {
        if ( Offered is not { } draft )
        {
            return false;
        }

        var config = draft.Config is { } settings && await session.Document.RestoreAsync( settings );
        var styles = draft.Styles is { } library && await session.Styles.RestoreAsync( library );
        if ( config || styles )
        {
            Offered = null;
            _owned = true;
        }

        return config || styles;
    }

    /// <summary>The user wants none of the offered edits.</summary>
    internal void Decline( )
    {
        Offered = null;
        _owned = true;
        Settle( );
    }

    /// <summary>The edits this window owned the draft of are saved or discarded, so the draft goes. An offer not answered yet stays.</summary>
    internal void Settle( )
    {
        if ( !_owned || _store is null )
        {
            return;
        }

        // A draft this window wrote went over an offer nobody has answered yet, so that one goes back.
        var settled = Offered is { } offer ? _store.Save( offer ) : _store.Delete( );
        if ( !settled.Success )
        {
            Console.Error.WriteLine( "Settings draft could not be removed: " + settled.Error );

            return;
        }

        _owned = false;
        _kept = null;
    }
}
