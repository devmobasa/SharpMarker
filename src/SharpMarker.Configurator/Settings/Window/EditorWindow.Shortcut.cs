using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private readonly Func<CancellationToken, Task<ShortcutSetup>> _detectShortcut;

    private TextBox? _toggleShortcutDraft;

    private ShortcutSettingsActions? _shortcutActions;

    private FieldParts ToggleShortcutField( FieldContext context )
    {
        var shown = context.Value?.GetValue<string>( );
        var field = new TextBox { Text = shown ?? "", Width = SettingsTheme.ControlWidth };
        _toggleShortcutDraft = field;
        field.TextChanged += ( _, _ ) =>
        {
            if ( _quiet.IsRunning || !ReferenceEquals( field, _toggleShortcutDraft ) )
            {
                return;
            }

            if ( ValidateToggleShortcutDraft( ) )
            {
                shown = ToggleShortcut.Normalize( field.Text );
                context.Change( JsonValue.Create( shown ) );
            }

            RefreshStatus( );
        };

        _shortcutActions ??= new ShortcutSettingsActions( _text.Background,
            _detectShortcut, ( ) => _session.Document.Config.Daemon.ToggleShortcut, SaveShortcutSettings );
        _shortcutActions.Retext( _text.Background );

        // A complete save can rebuild the page in another language while Apply is still awaiting the desktop.
        // Keep the action owner, its busy buttons and its eventual readback attached to the rebuilt page.
        if ( _shortcutActions.View.Parent is Panel parent )
        {
            parent.Children.Remove( _shortcutActions.View );
        }

        void Show( JsonNode? value )
        {
            var current = value?.GetValue<string>( );
            if ( current != shown )
            {
                shown = current;
                field.Text = current ?? "";
                ValidateToggleShortcutDraft( );
            }
        }

        return new( field, field, Show, Below: _platform.MacPreview || _platform.WindowsPreview ? null : _shortcutActions.View );
    }

    private static Task<ShortcutSetup> DetectShortcutAsync( CancellationToken stop )
    {
        var launcher = HyprlandBindText.InstalledLauncher( );

        return ShortcutSetup.DetectAsync( launcher, stop );
    }

    private bool ValidateToggleShortcutDraft( )
    {
        if ( _toggleShortcutDraft is not { } field )
        {
            return true;
        }

        if ( !IsToggleShortcutDraftValid( ) )
        {
            DataValidationErrors.SetErrors( field, [_text.Background.ShortcutInvalid] );

            return false;
        }

        DataValidationErrors.ClearErrors( field );

        return true;
    }

    private bool IsToggleShortcutDraftValid( ) => string.IsNullOrWhiteSpace( _toggleShortcutDraft?.Text ) ||
        PortalTrigger.Convert( _toggleShortcutDraft.Text ) is not null;

    private async Task<string?> SaveShortcutSettings( )
    {
        var saved = await Saving.SaveAsync( new SaveRequest( ) );

        return saved ? null : Saving.Bar.Detail;
    }
}
