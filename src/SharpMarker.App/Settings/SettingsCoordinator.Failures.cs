using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.App;

internal sealed partial class SettingsCoordinator
{
    private void RememberStartupFailure( ) => RememberConfigurationIssues( Loaded );

    private void RememberConfigurationIssues( ConfigLoadResult loaded, bool reload = false )
    {
        if ( loaded.Issues.Length == 0 )
        {
            _failures.Withdraw( FailureKind.Configuration );

            return;
        }

        var first = loaded.FileIssue ?? loaded.Issues[0];
        WorkerNotice notice;
        if ( first.Key is { } key )
        {
            notice = new ConfigurationIssuesNotice( Path.GetFileName( first.Path ), loaded.Issues.Length, key, first.Error, reload );
        }
        else
        {
            notice = new ConfigurationFileNotice( Path.GetFileName( first.Path ), first.Error, reload );
        }

        var field = FieldFor( first.Key );
        var button = SettingsButton.Settings;
        if ( first.Key?.StartsWith( SharpMarker.Config.PropertyNames.Keybindings, StringComparison.Ordinal ) == true )
        {
            button = SettingsButton.Shortcuts;
        }

        _failures.Tell( notice, button, FailureKind.Configuration, static ( ) => true, field );
    }

    private static ConfiguratorFieldTarget? FieldFor( string? key )
    {
        if ( key is null )
        {
            return null;
        }

        var target = ConfiguratorFieldTarget.Parse( key );
        if ( target is not null )
        {
            return target;
        }

        var parts = key.Split( ConfiguratorFieldNames.Separator );

        return parts.Length > 2 ? ConfiguratorFieldTarget.Parse( string.Join( ConfiguratorFieldNames.Separator, parts.Take( 2 ) ) ) : null;
    }

    private void TellSettingsFailure( SettingWritten written )
    {
        var file = written.Kind switch
        {
            SettingsWriteKind.StyleLibrary => _paths.Styles,
            SettingsWriteKind.ToolbarPreferences or SettingsWriteKind.OverlayPreferences => _paths.Ui,
            SettingsWriteKind.TourProgress => _paths.Onboarding,
            SettingsWriteKind.PaletteRecents => _paths.PaletteRecents,
            _ => Loaded.WritePath
        };
        var notice = new SettingsWriteFailureNotice( written.Kind, Path.GetFileName( file ), written.Result.Error, _languages );
        _failures.Tell( notice, written.Failure ?? SettingsButton.Settings, FailureKind.SettingsWrite, static ( ) => true );
    }
}
