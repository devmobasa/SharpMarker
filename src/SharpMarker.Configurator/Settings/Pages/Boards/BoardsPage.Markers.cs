using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>The Boards page's reset and opening a result on the page.</summary>
internal sealed partial class BoardsPage
{
    /// <summary>The page's reset: its settings back to their defaults. Templates are the user's own content and stay.</summary>
    internal ResetPrompt Reset { get; }

    /// <summary>Enables the page reset and refreshes the gallery and pending notices.</summary>
    internal void RefreshMarkers( )
    {
        Reset.Refresh( );
        DismissWhenEdited( );
        WithdrawWhenEdited( );
        RefreshGallery( );
    }

    /// <summary>
    /// Brings a setting row, or the card of the template with this id, into view, focuses its first field and highlights it. A key that
    /// names neither is ignored.
    /// </summary>
    internal void Reveal( string key )
    {
        if ( _generated.Field( key ) is not null )
        {
            (( ISettingsPage ) _generated).Reveal( key );
        }
        else if ( _entries.Find( entry => entry.Id == key ) is { } found )
        {
            Select( found );
            PageScroll.BringIntoView( found.View );
            found.Focus( onProblem: true );
            RowSpotlight.Show( found.View );
        }
    }

    private ResetPrompt PageReset( ) => new( _text.Controls, EditorNames.ResetPage( ConfiguratorSections.Boards ), _text.Editor.ResetPage,
        SettingsTheme.ControlHeight,
        ( ) => SettingsDefaults.Count( _generated.Snapshot, ConfiguratorSections.Boards ), ( ) => _generated.Snapshot.Stamp, ResetPage );

    private void ResetPage( )
    {
        _document.Update( config => SettingsDefaults.Reset( config, ConfiguratorSections.Boards ) );
        _changed( );
        _generated.Field( BoardKeys.Start )?.Focus( );
    }
}
