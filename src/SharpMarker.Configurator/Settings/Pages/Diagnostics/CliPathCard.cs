using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Foundation;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

internal sealed class CliPathCard
{
    private readonly CliPathText _text;

    private readonly Func<CliPathReading?> _inspect;

    private readonly Func<CliPathResult> _install;

    private readonly string _missing;

    private readonly SelectableTextBlock _reading = new( ) { TextWrapping = TextWrapping.Wrap };

    private readonly TextBlock _status = SettingsLayout.Note( "" );

    private readonly Button _add = new( );

    internal CliPathCard( CliPathText text, Func<CliPathReading?>? inspect = null, Func<CliPathResult>? install = null, bool mac = false )
    {
        _text = text;
        _inspect = inspect ?? CliPath.Inspect;
        _install = install ?? CliPath.Install;
        _missing = mac ? text.MacMissing : text.Missing;

        _add.Content = mac ? text.MacAdd : text.Add;
        _add.Theme = CompanionTheme.Kit.SecondaryButton;
        _add.Click += async ( _, _ ) => await RefreshAsync( add: true );

        var help = mac ? text.MacHelp : text.Help;
        var rows = new StackPanel { Spacing = CompanionTheme.Unit, Children = { SettingsLayout.Note( help ), _reading, _add, _status } };
        View = SettingsLayout.Card( rows );
        View.AttachedToVisualTree += async ( _, _ ) => await RefreshAsync( add: false );
    }

    internal Control View { get; }

    internal async Task RefreshAsync( bool add )
    {
        if ( !_add.IsEnabled )
        {
            return;
        }

        _add.IsEnabled = false;
        try
        {
            var (result, reading) = await Task.Run( ( ) => (add ? _install( ) : null, _inspect( )) );
            _reading.Text = reading is null ? _missing : _text.Binary( reading.Path, reading.Version );
            if ( result is not null )
            {
                _status.Text = _text.Feedback( result.Outcome, result.Path );
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _status.Text = _text.Failed;
        }
        finally
        {
            _add.IsEnabled = true;
        }
    }
}
