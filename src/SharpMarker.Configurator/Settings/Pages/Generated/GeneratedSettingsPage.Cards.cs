using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>The page's cards, folded or not, the notes that say which switch or choice a row needs, and the rows dimmed while they do nothing.</summary>
internal sealed partial class GeneratedSettingsPage
{
    private readonly Dictionary<string, Control> _cards = new( StringComparer.Ordinal );

    /// <param name="targetOf">Where a card goes: the page, or the panel of the page's tab that holds it.</param>
    private void AddSettingCards( Dictionary<string, StackPanel> cards, Func<string, StackPanel> targetOf )
    {
        foreach ( var (group, rows) in cards.OrderBy( pair => SettingsCatalog.OrderOf( pair.Key ) ) )
        {
            var page = targetOf( group );
            QuietRepeatedNotes( rows );
            SettingsLayout.Separate( rows );
            var metadata = SettingsCatalog.Group( Section, group, Text.Settings, Text.Structure );
            var card = SettingsLayout.Card( rows );
            var content = new StackPanel { Spacing = CompanionTheme.Unit };
            content.Children.Add( card );
            var note = GroupNote( group );
            if ( note.Length > 0 )
            {
                content.Children.Add( SettingsLayout.Note( note ) );
            }

            Control target;
            if ( IsCollapsedGroup( Section, group ) )
            {
                target = new Expander
                {
                    IsExpanded = cards.Count == 1 || _host.Memory.UnfoldedCards.Contains( (Section, group) ),
                    Header = FoldedHeader( group, rows.Children.OfType<Border>( ).Count( ), 0 ),
                    Content = content,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    BorderThickness = new Thickness( 0 ),
                    Padding = new Thickness( 0 ),
                    Resources = { ["ExpanderContentDownBorderThickness"] = new Thickness( 0 ) }
                };

                RememberUnfolding( ( Expander ) target, group );
                page.Children.Add( target );
            }
            else
            {
                var title = SettingsLayout.CardTitle( metadata.Title );
                page.Children.Add( title );
                page.Children.Add( content );
                target = card;
            }

            target.Name = CardName( Section, group );
            target.Focusable = true;
            target.IsTabStop = false;
            _cards[group] = target;
            _host.AfterCard( Section, group, page );
        }
    }

    private void RememberUnfolding( Expander card, string group )
    {
        card.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property != Expander.IsExpandedProperty )
            {
                return;
            }

            if ( card.IsExpanded )
            {
                _host.Memory.UnfoldedCards.Add( (Section, group) );
            }
            else
            {
                _host.Memory.UnfoldedCards.Remove( (Section, group) );
            }
        };
    }

    /// <summary>
    /// Cards folded away until opened: Advanced settings of the overlay, background service, rendering and logging, and the status bar's look,
    /// which sits below what the status bar shows.
    /// </summary>
    private static bool IsCollapsedGroup( string section, string group ) =>
        (group == StructureNames.Advanced && section is
            SettingsCatalogNames.Overlay or SettingsCatalogNames.Daemon or SettingsCatalogNames.Performance or SettingsCatalogNames.Logging) ||
        group == StructureNames.StatusLook;

    /// <summary>A folded card's header: its title, its rows and how many of them are changed.</summary>
    private string FoldedHeader( string group, int rows, int changed )
    {
        if ( group == StructureNames.Advanced )
        {
            return Text.Structure.Advanced( rows, changed );
        }

        return Text.Structure.Folded( SettingsCatalog.Group( Section, group, Text.Settings, Text.Structure ).Title, rows, changed );
    }

    private static string CardName( string section, string group ) => StructureNames.CardPrefix + section + NameParts.Separator + group;

    private string GroupNote( string group )
    {
        if ( Section == ConfiguratorSections.Overlay && group == StructureNames.Status )
        {
            return Text.Structure.StatusChoices;
        }

        if ( Section == SettingNames.Session && group == StructureNames.Saving )
        {
            return Text.Editor.AutosaveNote;
        }

        if ( group == StructureNames.Advanced )
        {
            return Section switch
            {
                SettingsCatalogNames.Performance => Text.Structure.RestartRendering,
                SettingsCatalogNames.Daemon => Text.Structure.RestartDaemon,
                _ => ""
            };
        }

        return "";
    }

    /// <summary>Each folded card's header counts its rows and how many of them are changed.</summary>
    private void RefreshCardCounts( SettingsChangeSummary changes )
    {
        foreach ( var (group, control) in _cards )
        {
            if ( control is not Expander expander )
            {
                continue;
            }

            var count = changes.InGroup( Section, group );
            var total = _rows.Values.Count( row => row.Structure.Group == group );
            expander.Header = FoldedHeader( group, total, count );
        }
    }

    private void OpenSettingCard( string key )
    {
        var group = SettingsCatalog.Structure( Section, key ).Group;
        ShowTabOf( group );
        if ( _cards.GetValueOrDefault( group ) is Expander expander )
        {
            expander.IsExpanded = true;
            _host.Pane.UpdateLayout( );
        }
    }

    /// <summary>Brings a card into view, unfolded and on its tab, focuses it and spotlights it; a group without a card reveals nothing.</summary>
    internal void RevealCard( string group )
    {
        if ( !_cards.TryGetValue( group, out var card ) )
        {
            return;
        }

        ShowTabOf( group );

        if ( card is Expander expander )
        {
            expander.IsExpanded = true;
            _host.Pane.UpdateLayout( );
        }

        PageScroll.BringIntoView( card );
        card.Focus( NavigationMethod.Directional );
        RowSpotlight.Show( card );
    }

    /// <summary>The notes below a row's label: the switch it needs and the choice it needs, each named and kept so a card can quiet repeats.</summary>
    private RowNotes AddSettingNotes( StackPanel labels, string key )
    {
        if ( SettingsCatalog.Setting( Section, key, Text ).Note is { } explanation )
        {
            labels.Children.Add( SettingsLayout.Note( explanation ) );
        }

        var structure = SettingsCatalog.Structure( Section, key );
        (string Parent, TextBlock Note)? prerequisite = null;
        if ( structure.Requires is { } parent )
        {
            var note = SettingsLayout.Note( Text.Structure.UsedWhen( LabelOf( parent ) ) );
            note.Name = FieldNames.Of( Section, key ) + StructureNames.NoteSuffix;
            labels.Children.Add( note );
            prerequisite = (parent, note);
        }

        (ChoicePrerequisite Choice, TextBlock Note)? chosenNote = null;
        if ( structure.Choice is { } choice )
        {
            var chosen = SettingsLayout.Note( ChoiceNote( choice ) );
            chosen.Name = FieldNames.Of( Section, key ) + StructureNames.ChoiceNoteSuffix;
            labels.Children.Add( chosen );
            chosenNote = (choice, chosen);
        }

        return new RowNotes( prerequisite, chosenNote );
    }

    private string LabelOf( string key ) => SettingRowBuilder.Label( Section, key, Text );

    /// <summary>"Used when Page size is Custom": the choice a row needs and the value, as the choice's control names it.</summary>
    private string ChoiceNote( ChoicePrerequisite choice ) =>
        Text.Structure.UsedWhenChosen( LabelOf( choice.Parent ), ChoiceCaptions.Caption( choice.Parent, choice.Token, Text.Choices ) );

    /// <summary>
    /// A card says once which switch its rows need: not at all when that switch is a row of the card, which the rows needing it follow
    /// indented and dimmed while it is off, and otherwise on the first row that needs it. A choice a row needs is named on the first row
    /// that needs it, as its rows need not follow it.
    /// </summary>
    private void QuietRepeatedNotes( StackPanel rows )
    {
        // Touch keeps the prerequisite explicit on both editable tap switches, even beside their parent in the same card.
        if ( Section == TouchNames.Section )
        {
            return;
        }

        var noted = new HashSet<string>( StringComparer.Ordinal );
        var chosen = new HashSet<ChoicePrerequisite>( );
        foreach ( var row in rows.Children.OfType<Border>( ) )
        {
            if ( NotesOn( row ) is not { } notes )
            {
                continue;
            }

            if ( notes.Prerequisite is { } found )
            {
                found.Note.IsVisible = !IsRowOfCard( found.Parent, rows ) && noted.Add( found.Parent );
            }

            if ( notes.Choice is { } choice )
            {
                choice.Note.IsVisible = chosen.Add( choice.Choice );
            }
        }
    }

    /// <summary>The notes on a row of a card, or none for a border that is no setting's row.</summary>
    private RowNotes? NotesOn( Border row ) => _rows.Values.FirstOrDefault( setting => setting.Marker.Row == row )?.Notes;

    private bool IsRowOfCard( string key, StackPanel rows ) =>
        _rows.TryGetValue( key, out var setting ) && setting.Marker.Row is { } row && rows.Children.Contains( row );

    /// <summary>
    /// Dims each row that does nothing now, all from one snapshot of the configuration: rows are built undimmed, and a rebuild and every
    /// refresh of the controls pass the snapshot they already made. A row depends on its own section's settings alone, so the window asks
    /// again only the pages whose section changed.
    /// </summary>
    internal void RefreshPrerequisites( ConfigSnapshot snapshot )
    {
        foreach ( var setting in _rows.Values )
        {
            if ( setting.Structure is { Requires: null, Choice: null } || setting.Marker.Row is not { } row )
            {
                continue;
            }

            var inactive = IsInactive( snapshot.Section( Section ), setting.Structure );
            row.Opacity = inactive ? StructureNames.InactiveOpacity : 1;
        }
    }

    /// <summary>The row does nothing now: the switch it needs is off, unless that switch is a runtime seed, or its choice holds another value.</summary>
    private bool IsInactive( JsonObject? settings, SettingStructure structure ) =>
        (structure is { Requires: { } parent, RuntimeSeed: false } && IsPrerequisiteOff( settings, parent )) ||
        (structure.Choice is { } choice && !IsChosen( settings, choice ));

    private static bool IsChosen( JsonObject? settings, ChoicePrerequisite choice ) => settings?[choice.Parent]?.GetValue<string>( ) == choice.Token;

    private bool IsPrerequisiteOff( JsonObject? settings, string key )
    {
        if ( IsSwitchOff( settings, key ) )
        {
            return true;
        }

        var parent = SettingsCatalog.Structure( Section, key );

        return parent is { Requires: { } ancestor, RuntimeSeed: false } && IsPrerequisiteOff( settings, ancestor );
    }

    /// <summary>
    /// A switch is off as its row shows it: false, or unset where unset means off, as native tablet input's unset rollout default does.
    /// </summary>
    private bool IsSwitchOff( JsonObject? settings, string key )
    {
        if ( settings?[key] is { } value )
        {
            return value.GetValue<bool>( ) == false;
        }

        return Field( key ) is CheckBox { IsChecked: not true };
    }
}
