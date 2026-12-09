using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    private const string ProfilePickPrefix = "profile_pick_";

    private const string ProfileSwatchesPrefix = "profile_swatches_";

    private readonly Dictionary<string, (RadioButton Choice, ColorSwatchStrip Swatches)> _builtIns = [];

    private ImmutableArray<ColorPalette> _shownPalettes;

    private RadioButton PickProfile( string name, string label, Func<string> id )
    {
        var button = new RadioButton
        {
            Name = name,
            GroupName = ProfilePickPrefix,
            Theme = SettingsTheme.PreviewChoice,
            Padding = new Thickness( CompanionTheme.Unit )
        };

        ShowCaption( button, label );
        button.IsCheckedChanged += ( _, _ ) =>
        {
            if ( _quiet.IsRunning || button.IsChecked != true )
            {
                return;
            }

            var selected = id( );
            if ( selected != ActiveProfile( ) )
            {
                Update( config => config with { Active = selected } );
            }
        };

        return button;
    }

    private static void ShowCaption( RadioButton button, string label )
    {
        button.Content = label;
        AutomationProperties.SetName( button, label );
    }

    private string ActiveProfile( ) => _document.Config.RenderProfiles.StartingId( _document.Config.Overlay.ColorProfile );

    void ISettingsPage.Refresh( SettingsSession session )
    {
        if ( _active.SelectedItem is Choice chosen && chosen.Id != ActiveProfile( ) )
        {
            ShowChoices( );
        }

        RefreshBuiltInSwatches( session.Styles.Library.Palettes );
    }

    private void ShowActiveCards( )
    {
        var active = ActiveProfile( );
        foreach ( var (id, card) in _builtIns )
        {
            card.Choice.IsChecked = id == active;
        }

        foreach ( var editor in _editors )
        {
            editor.ShowActive( active );
        }
    }

    private void RefreshBuiltInSwatches( ImmutableArray<ColorPalette> palettes )
    {
        if ( _shownPalettes == palettes )
        {
            return;
        }

        ShowBuiltInSwatches( );
        _shownPalettes = palettes;
    }

    private void ShowBuiltInSwatches( )
    {
        var sources = _palette( )
            .Distinct( StringComparer.OrdinalIgnoreCase )
            .Take( QuickColorSlots.KeyedCount )
            .ToArray( );

        foreach ( var (id, card) in _builtIns )
        {
            card.Swatches.Show( SwatchColours( StylePreviewRenderer.ProfileMappings( id, sources ) ) );
        }
    }

    private static IEnumerable<Rgba> SwatchColours( IEnumerable<RenderColorMapping> mappings )
    {
        foreach ( var mapping in mappings )
        {
            if ( Rgba.TryParseHex( mapping.To, out var color ) )
            {
                yield return color;
            }
        }
    }
}
