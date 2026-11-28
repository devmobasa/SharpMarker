using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    private readonly Dictionary<string, SettingMarker> _settingMarkers = [];

    internal string DescribeSetting( string key, JsonNode? value )
    {
        if ( key is RenderProfileNames.ActiveKey or RenderProfileNames.ExportProfileKey )
        {
            var id = value?.GetValue<string>( ) ?? RenderProfileNames.Normal;
            if ( _text.Profiles.BuiltIns.TryGetValue( id, out var caption ) )
            {
                return caption;
            }

            return _document.Config.RenderProfiles.Profiles.FirstOrDefault( profile => profile.Id == id )?.Name ?? id;
        }

        if ( key == RenderProfileFields.Export )
        {
            var choice = Enum.Parse<RenderProfileExport>( value!.GetValue<string>( ), true );

            return _text.Profiles.ExportChoices[choice];
        }

        return value?.GetValue<bool>( ) == true ? _text.Controls.On : _text.Controls.Off;
    }

    private void RefreshSettingMarkers( )
    {
        var snapshot = new ConfigSnapshot( _document.Config );
        foreach ( var (key, marker) in _settingMarkers )
        {
            marker.Show( SettingsDefaults.IsModified( snapshot, RenderProfileNames.Section, key ) );
        }
    }

    private void ResetSetting( string key )
    {
        _document.Update( config => SettingsJson.With( config, RenderProfileNames.Section, WithDefault( config, key ) ) );
        ShowChoices( );
        ShowResetControl( key );
        RefreshSettingMarkers( );
        _changed( );
    }

    /// <summary>The section's settings with one of them back at its default.</summary>
    private static JsonObject WithDefault( AppConfig config, string key )
    {
        var settings = SettingsJson.Serialize( config, RenderProfileNames.Section );
        settings[key] = SettingsDefaults.DefaultOf( RenderProfileNames.Section, key )?.DeepClone( );

        return settings;
    }

    private void ShowResetControl( string key )
    {
        _quiet.Run( ( ) => ShowDefault( key ) );
        _fields[key].Focus( );
    }

    /// <summary>The control of a field at its default, as a reset leaves it, without writing it back.</summary>
    private void ShowDefault( string key )
    {
        var value = SettingsDefaults.DefaultOf( RenderProfileNames.Section, key );
        if ( _fields[key] is CheckBox check )
        {
            check.IsChecked = value!.GetValue<bool>( );
        }
        else if ( key == RenderProfileFields.Export && _fields[key] is ComboBox combo )
        {
            combo.SelectedItem = Enum.Parse<RenderProfileExport>( value!.GetValue<string>( ), true );
        }
    }
}
