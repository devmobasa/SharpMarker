using System.Collections.Immutable;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// The Presets &amp; colours page: the quick-colour palettes, the five preset slots and the named presets of the style library, each in
/// cards whose controls edit the library's draft in place. The library is the document's, saved with the settings; problems that would
/// make the store refuse it show on the card they belong to. Edits that change the structure, such as adding a colour or deleting a
/// palette, build the affected cards again, so a card's number always names what it edits.
/// </summary>
internal sealed partial class PresetsPage
{
    internal ConfiguratorText Text { get; }

    private readonly StyleLibraryDocument _styles;

    private readonly Func<AppConfig> _config;

    private readonly Action _changed;

    /// <summary>Whether the page still shows what the documents hold; a page a rebuild or a load has retired writes nothing.</summary>
    private readonly Func<bool> _current;

    private readonly List<PaletteCard> _paletteCards = [];

    private readonly List<SlotCard> _slotCards = [];

    private readonly List<PresetRow> _presetRows = [];

    private AppConfig? _shownConfig;

    private StyleLibrary? _shownLibrary;

    /// <param name="styles">The edited style library.</param>
    /// <param name="config">The edited configuration, which gives the thickness limits and the key bindings the empty slots name.</param>
    /// <param name="changed">Runs after an edit.</param>
    /// <param name="current">Whether the page still belongs to the window's current build and the settings' current content.</param>
    internal PresetsPage( StyleLibraryDocument styles, Func<AppConfig> config, Action changed, ConfiguratorText text, Func<StylePreviewRenderer> renderer,
        Func<bool>? current = null )
    {
        _current = current ?? (( ) => true);
        Text = text;
        _styles = styles;
        _config = config;
        _changed = changed;
        _previewRenderer = renderer;
        Reset = new ResetPrompt( Text.Controls, EditorNames.ResetPage( ConfiguratorSections.Presets ), Text.Presets.ResetPage, SettingsTheme.ControlHeight,
            ( ) => PresetsDefaults.Count( Library ), State, ResetPage );
        View = SettingsLayout.Page( SettingsCatalog.Title( ConfiguratorSections.Presets, text ),
            SettingsCatalog.SectionDescription( ConfiguratorSections.Presets, text ),
            Reset.View );

        BuildPaletteSection( );
        BuildSlotSection( );
        BuildPresetSection( );
        FillPalettes( );
        FillSlots( );
        FillPresets( );
        Refresh( );
    }

    internal StackPanel View { get; }

    Control ISettingsPage.View => View;

    /// <summary>Reveals a card or a row by the key a search result or an issue names; the page takes every key it is asked for.</summary>
    bool ISettingsPage.Reveal( string key )
    {
        Reveal( key );

        return true;
    }

    /// <summary>Shows the style library's issues, follows an edit made anywhere in the window, and enables the page's reset when it can act.</summary>
    void ISettingsPage.Refresh( SettingsSession session )
    {
        ShowIssues( session.StyleIssues( ) );
        Follow( session.Snapshot.Config );
        Reset.Refresh( );
    }

    void ISettingsPage.Rescale( ) => Refresh( );

    /// <summary>The page's reset: the built-in palettes and presets, and empty slots.</summary>
    internal ResetPrompt Reset { get; }

    internal StyleLibrary Library => _styles.Library;

    internal int PaletteCount => Library.Palettes.Length;

    internal float MinimumWidth => _config( ).Drawing.MinThickness;

    internal float MaximumWidth => _config( ).Drawing.MaxThickness;

    internal PresetSlot? Slot( int index ) => index < Library.Slots.Length ? Library.Slots[index] : null;

    /// <summary>Applies an edit to the draft; when it changes the library, takes back any open question and reports the change.</summary>
    internal void Edit( Func<StyleLibrary, StyleLibrary> change )
    {
        // A card's text boxes report their text a moment after it is set, so a card a rebuild has retired can still report.
        if ( !_current( ) )
        {
            return;
        }

        var before = Library;
        _styles.Update( change );

        // A change that leaves the library as it was, such as text a box reports after it is built, takes nothing back.
        if ( ReferenceEquals( before, Library ) )
        {
            return;
        }

        Withdraw( );
        Refresh( );
        _changed( );
    }

    internal void Withdraw( )
    {
        foreach ( var confirm in AllConfirms( ) )
        {
            confirm.Withdraw( );
        }
    }

    /// <summary>Shows each problem on the card it belongs to, and clears the cards that have none.</summary>
    internal void ShowIssues( ImmutableArray<PresetIssue> issues )
    {
        foreach ( var card in _paletteCards )
        {
            card.ShowIssue( Message( issues, PresetIssueTarget.Palette, card.Index ) );
        }

        foreach ( var card in _slotCards )
        {
            card.ShowIssue( Message( issues, PresetIssueTarget.Slot, card.Index ) );
        }

        foreach ( var row in _presetRows )
        {
            row.ShowIssue( Message( issues, PresetIssueTarget.Preset, row.Index ) );
        }

        ShowLibraryIssue( Message( issues, PresetIssueTarget.Library, 0 ) );
    }

    /// <summary>Brings the card or row a search result names into view, focuses it and highlights it. Anything else is ignored.</summary>
    internal void Reveal( string key )
    {
        if ( key == PresetsNames.AddBuiltInPalette && _addBuiltIn.Parent is Control buttons )
        {
            PageScroll.BringIntoView( buttons );
            _addBuiltIn.Focus( );
            RowSpotlight.Show( buttons );

            return;
        }

        var (prefix, index) = Split( key );
        if ( prefix == PresetsNames.PalettePrefix && _paletteCards.Find( card => card.Index == index ) is { } palette )
        {
            palette.Reveal( );
        }
        else if ( prefix == PresetsNames.SlotPrefix && _slotCards.Find( card => card.Index == index ) is { } slot )
        {
            slot.Reveal( );
        }
        else if ( prefix == PresetsNames.PresetPrefix && _presetRows.Find( row => row.Index == index ) is { } preset )
        {
            preset.Reveal( );
        }
    }

    /// <summary>Focuses the control with this name, when it exists and can take the focus.</summary>
    internal void FocusNamed( string name )
    {
        var found = View
            .GetLogicalDescendants( )
            .Concat( View.GetVisualDescendants( ) )
            .OfType<Control>( )
            .FirstOrDefault( control => control.Name == name && control.IsEnabled );

        found?.Focus( );
    }

    /// <summary>
    /// Brings the parts that depend on the configuration up to date: the limits of the width sliders, the keys the empty slots name and
    /// the keys of the keyed quick colours.
    /// </summary>
    internal void Refresh( )
    {
        var config = _config( );
        _shownConfig = config;
        _shownLibrary = Library;
        foreach ( var card in _slotCards )
        {
            card.ShowLimits( config.Drawing.MinThickness, config.Drawing.MaxThickness );
            card.ShowKeys( config, Slot( card.Index ) );
        }

        foreach ( var card in _paletteCards )
        {
            card.ShowKeys( config );
        }

        UpdatePaletteButtons( );
        RefreshPreviews( );
        Reset.Refresh( );
    }

    /// <summary>
    /// Refreshes after an edit anywhere in the window, unless neither the configuration nor the library changed since the last refresh, as when
    /// this page's own edit, which refreshed it already, reports the change to the window.
    /// </summary>
    internal void Follow( AppConfig config )
    {
        if ( ReferenceEquals( config, _shownConfig ) && ReferenceEquals( Library, _shownLibrary ) )
        {
            return;
        }

        Refresh( );
    }

    private IEnumerable<ConfirmAction> AllConfirms( ) => _paletteCards
        .Select( card => card.Delete )
        .Concat( _slotCards.Select( card => card.Clear ) )
        .Concat( _presetRows.Select( row => row.Delete ) )
        .Append( _restore )
        .OfType<ConfirmAction>( );

    private string State( ) => Convert.ToHexString( StyleLibraryFingerprint.Canonical( Library ) );

    private void ResetPage( )
    {
        _styles.Update( _ => StyleLibrary.BuiltIns );
        FillPalettes( );
        FillSlots( );
        FillPresets( );
        Refresh( );
        _changed( );
        FocusNamed( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) );
    }

    private string? Message( ImmutableArray<PresetIssue> issues, PresetIssueTarget target, int index )
    {
        var messages = issues
            .Where( issue => issue.Target == target && issue.Index == index )
            .Select( issue => Text.Presets.Problem( issue, Text.Documents ) )
            .ToArray( );

        return messages.Length == 0 ? null : string.Join( ' ', messages );
    }

    private static (string Prefix, int Index) Split( string key )
    {
        var cut = key.LastIndexOf( '_' );
        if ( cut < 0 || !int.TryParse( key.AsSpan( cut + 1 ), NumberStyles.None, CultureInfo.InvariantCulture, out var index ) )
        {
            return ("", -1);
        }

        return (key[..(cut + 1)], index);
    }
}
