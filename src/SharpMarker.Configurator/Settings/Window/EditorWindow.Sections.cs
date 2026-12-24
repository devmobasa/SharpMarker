using Avalonia;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private readonly Dictionary<string, Vector> _sectionOffsets = [];

    private string? _pageSection;

    private bool IsColourPage => _pageSection is ConfiguratorSections.Presets or RenderProfileNames.Section;

    /// <summary>A section chosen with the keyboard: the results view closes and the section shows.</summary>
    private void OnSectionChosen( )
    {
        if ( _retexting.IsRunning )
        {
            return;
        }

        _sidebar.Reveal( _sections.SelectedItem as ListBoxItem );
        if ( _sections.SelectedItem is not ListBoxItem { Tag: string section } || section == _section && _search.View is not PaneView.Changed )
        {
            return;
        }

        _search.Clear( );
        ShowSection( section );
    }

    /// <summary>The page pane: the search results while the box has words and no result is open, else the selected section's page.</summary>
    private void ShowPage( )
    {
        RememberSectionOffset( );
        WithdrawPrompts( );
        foreach ( var page in _pages.Values )
        {
            page.Leave( );
        }

        _search.ShowContent( ( ) => _changes.Page( Snapshot.Changes ), ( ) => Page( _section ) );
        _pageSection = _search.View is PaneView.Section or PaneView.Opened ? _section : null;
        Saving.Bar.ShowPageActions( IsColourPage );
        UpdateLayout( );
        PageScroll.ScrollTo( _page, _pageSection is { } section ? _sectionOffsets.GetValueOrDefault( section ) : default );
    }

    private void RememberSectionOffset( )
    {
        if ( _pageSection is { } section )
        {
            _sectionOffsets[section] = _page.Offset;
        }
    }
}
