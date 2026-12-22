using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// One named preset's row: a swatch of its colour, an editable name with the tool under it, Up and Down, and Delete with its question,
/// which is not offered for the last preset. A row is built for one state of the library, and the page builds it again after a reorder or
/// a deletion, so a row's number always names its preset.
/// </summary>
internal sealed class PresetRow
{
    internal const string NameSuffix = "name";

    internal const string UpSuffix = "up";

    internal const string DownSuffix = "down";

    internal const string DeleteSuffix = "delete";

    private const double ToolSize = 28;

    private readonly PresetsPage _page;

    private readonly string _prefix;

    private readonly TextBox _name;

    private readonly TextBlock _problem = new( ) { Foreground = CompanionTheme.Brushes.Danger.Foreground, TextWrapping = TextWrapping.Wrap, IsVisible = false };

    private readonly RowNames _names;

    private readonly bool _built;

    /// <param name="page">The page the row is on.</param>
    /// <param name="index">The preset's place in the library.</param>
    /// <param name="preset">The preset as the library holds it.</param>
    /// <param name="count">How many presets there are.</param>
    internal PresetRow( PresetsPage page, int index, ToolPreset preset, int count )
    {
        _page = page;
        Index = index;
        _prefix = PresetsNames.Scope( PresetsNames.PresetPrefix, index );
        _names = new RowNames( page.Text.Controls, preset.Name );
        _name = NameBox( preset.Name );
        Delete = DeleteAction( preset, count > 1 );
        var rows = new StackPanel { Spacing = 4 };
        rows.Children.Add( Line( preset, count ) );
        rows.Children.Add( Delete.Prompt );
        AutomationProperties.SetLiveSetting( _problem, AutomationLiveSetting.Polite );
        rows.Children.Add( _problem );
        View = new Border
        {
            Name = _prefix + PresetsNames.RowPart,
            Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            Child = rows
        };
        _built = true;
    }

    internal Border View { get; }

    internal int Index { get; }

    internal ConfirmAction Delete { get; }

    /// <summary>Brings the row into view, focuses its name and highlights it.</summary>
    internal void Reveal( )
    {
        PageScroll.BringIntoView( View );
        _name.Focus( );
        _name.SelectAll( );
        RowSpotlight.Show( View );
    }

    internal void ShowIssue( string? message )
    {
        AutomationProperties.SetHelpText( _name, message );
        _problem.Text = message;
        _problem.IsVisible = message is not null;
    }

    private TextBox NameBox( string value )
    {
        var box = new TextBox
        {
            Name = _prefix + NameSuffix,
            Text = value,
            MaxLength = StyleLibraryLimits.MaximumNameLength,
            PlaceholderText = _page.Text.Presets.PresetName
        };

        AutomationProperties.SetName( box, _page.Text.Controls.Named( _page.Text.Presets.PresetName, PresetNames.Number( Index ) ) );
        box.TextChanged += ( _, _ ) => OnNameEdited( box.Text ?? "" );

        return box;
    }

    private void OnNameEdited( string name )
    {
        if ( _built )
        {
            _names.Rename( name );
            NameDelete( Delete, name );
            _page.Edit( library => StyleEdits.RenamePreset( library, Index, name ) );
        }
    }

    /// <summary>Makes the question and what a screen reader calls Delete name the preset as it is called now.</summary>
    private void NameDelete( ConfirmAction delete, string name )
    {
        if ( string.IsNullOrWhiteSpace( name ) )
        {
            delete.Question = _page.Text.Presets.DeletePresetHelp;
            AutomationProperties.SetName( delete.Trigger, _page.Text.Presets.DeletePresetHelp );

            return;
        }

        delete.Question = _page.Text.Presets.DeleteQuestion( name );
        AutomationProperties.SetName( delete.Trigger, _page.Text.Presets.DeletePresetName( name ) );
    }

    private ConfirmAction DeleteAction( ToolPreset preset, bool allowed )
    {
        var delete = new ConfirmAction( _page.Text.Controls, _prefix + DeleteSuffix, _page.Text.Presets.Delete, _page.Text.Presets.Delete,
            SettingsTheme.ControlHeight, ( ) => _page.DeletePreset( Index ) );
        NameDelete( delete, preset.Name );
        delete.Trigger.IsEnabled = allowed;
        ToolTip.SetTip( delete.Trigger, allowed ? _page.Text.Presets.DeletePresetHelp : _page.Text.Presets.KeepPreset );

        return delete;
    }

    private Grid Line( ToolPreset preset, int count )
    {
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*,Auto,Auto,Auto" ), ColumnSpacing = CompanionTheme.Unit };
        line.Children.Add( _page.PresetPreview( Index ) );
        var names = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add( _name );
        names.Children.Add( new TextBlock
        {
            Text = _page.Text.Presets.Tools[preset.Tool],
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = CompanionTheme.Brushes.TextMuted
        } );
        Grid.SetColumn( names, 1 );
        line.Children.Add( names );
        Place( line, Move( UpSuffix, IconButtons.Up, _page.Text.Presets.MovePresetUp, -1, Index > 0 ), 2 );
        Place( line, Move( DownSuffix, IconButtons.Down, _page.Text.Presets.MovePresetDown, 1, Index < count - 1 ), 3 );
        Place( line, Delete.Trigger, 4 );

        return line;
    }

    private static void Place( Grid line, Control control, int column )
    {
        Grid.SetColumn( control, column );
        line.Children.Add( control );
    }

    private Button Move( string suffix, Geometry glyph, string label, int step, bool enabled )
    {
        var button = _names.Add( IconButtons.Create( _prefix + suffix, glyph, label, ToolSize ), label );
        button.IsEnabled = enabled;
        button.Click += ( _, _ ) => _page.MovePreset( Index, step, suffix );

        return button;
    }
}
