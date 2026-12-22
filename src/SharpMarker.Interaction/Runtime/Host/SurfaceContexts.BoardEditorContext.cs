using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// What the board editor may do besides showing widgets: show its draft on the canvas, keep it, and open the colour picker and the name
/// prompt over itself.
/// </summary>
internal sealed class BoardEditorContext : IBoardEditorContext
{
    private readonly InteractionRuntime _owner;

    /// <summary>The name prompt the editor opens over itself, which closes with it.</summary>
    private static readonly SurfaceId NamePrompt = new( LocalNames.BoardName );

    internal BoardEditorContext( InteractionRuntime owner ) => _owner = owner;

    public UiText UiText => _owner.UiText;

    /// <summary>Draws the board as the draft would leave it, until the editor closes.</summary>
    public void Show( Board draft ) => _owner.State.BoardDraft = draft;

    /// <summary>The editor closed, however it closed: its draft is no longer drawn, and the picker and prompt it opened close with it.</summary>
    public void Closed( )
    {
        _owner.State.BoardDraft = null;
        _owner.State.Surfaces.Remove( new SurfaceId( SurfaceNames.Picker ) );
        _owner.State.Surfaces.Remove( NamePrompt );
    }

    /// <summary>Keeps the draft, as an edit of the session like any other board change.</summary>
    public Outcome Keep( Board draft ) => _owner.Scenes.EditBoard( draft );

    /// <summary>
    /// Opens the colour picker at <paramref name="color"/> under <paramref name="anchor"/>: what it shows goes to <paramref name="chosen"/>, and
    /// giving it up calls <paramref name="canceled"/>.
    /// </summary>
    public Outcome PickColor( Rgba color, Rect2 anchor, Action<Rgba> chosen, Action canceled )
    {
        var edit = new ColorEdit( chosen, ( ) => Outcome.Consumed, canceled ) { Caption = static text => text.BoardColor };
        _owner.State.Surfaces.Push( new ColorPickerSurface( _owner.Picker, edit, color, anchor ) );

        return Outcome.Consumed;
    }

    /// <summary>Whether <paramref name="editor"/> is still open; what its picker or prompt sends once it has closed is dropped.</summary>
    public bool IsOpen( ISurface editor ) => _owner.State.Surfaces.Items.Contains( editor );

    /// <summary>Asks for a name other than <paramref name="present"/>; a kept one goes to <paramref name="named"/>.</summary>
    public Outcome Name( string present, Action<string> named )
    {
        var request = new NameRequest( UiText.Prompt.BoardNameLabel, UiText.BoardEditor.RenameHint, present )
        {
            Validate = static text => text.Trim( ).Length is >= 1 and <= DocumentNames.BoardNameCharacters
        };

        return _owner.Chrome.OpenPrompt( NamePrompt.Value, request, text =>
        {
            named( text.Trim( ) );

            return Outcome.Consumed;
        } );
    }

    public void Close( SurfaceId id ) => _owner.State.Surfaces.Remove( id );
}

file static class LocalNames
{
    internal const string BoardName = "board-name";
}
