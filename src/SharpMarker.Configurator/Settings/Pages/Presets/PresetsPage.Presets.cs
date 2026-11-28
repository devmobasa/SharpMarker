using Avalonia;
using Avalonia.Controls;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>The Named presets section of the Presets page: one row for each preset, with its name, tool and colour.</summary>
internal sealed partial class PresetsPage
{
    private readonly StackPanel _presetList = new( );

    private void BuildPresetSection( )
    {
        View.Children.Add( SettingsLayout.CardTitle( Text.Presets.NamedPresets ) );
        View.Children.Add( SettingsLayout.Note( Text.Presets.NamedPresetsHelp ) );

        View.Children.Add( SettingsLayout.Card( _presetList ) );
    }

    private void FillPresets( ) => FillPresets( null );

    private void FillPresets( string? focus )
    {
        DisposePreviews( _presetPreviews );
        _presetList.Children.Clear( );
        _presetRows.Clear( );
        var library = Library;
        for ( var index = 0; index < library.Presets.Length; index++ )
        {
            var row = new PresetRow( this, index, library.Presets[index], library.Presets.Length );
            _presetRows.Add( row );
            _presetList.Children.Add( row.View );
        }

        SettingsLayout.Separate( _presetList );
        ShowIssues( PresetsValidation.Diagnose( library ) );
        if ( focus is not null )
        {
            FocusNamed( focus );
        }
    }

    internal void MovePreset( int index, int step, string suffix )
    {
        Edit( library => StyleEdits.MovePreset( library, index, step ) );
        var target = index + step;
        var more = step < 0 ? target > 0 : target < Library.Presets.Length - 1;
        RebuildPresets( PresetsNames.PresetName( target, more ? suffix : PresetRow.NameSuffix ) );
    }

    internal void DeletePreset( int index )
    {
        Edit( library => StyleEdits.DeletePreset( library, index ) );
        RebuildPresets( PresetsNames.PresetName( Math.Min( index, Library.Presets.Length - 1 ), PresetRow.NameSuffix ) );
    }

    /// <summary>Builds the rows again after a reorder or a deletion, then focuses the control with this name.</summary>
    internal void RebuildPresets( string? focus )
    {
        FillPresets( focus );
        Refresh( );
    }
}
