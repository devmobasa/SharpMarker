using Avalonia.Controls;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator;

/// <summary>Readback is explicit: constructing or searching Settings never contacts the desktop or applies a binding.</summary>
internal sealed class ShortcutSettingsActions
{
    internal const string ReadName = "shortcut.read";

    internal const string ApplyName = "shortcut.apply";

    internal const string StatusName = "shortcut.status";

    private const int ActionTimeoutSeconds = 30;

    private BackgroundText _text;

    private readonly Func<CancellationToken, Task<ShortcutSetup>> _detect;

    private readonly Func<string?> _configured;

    private readonly Func<Task<string?>> _save;

    private readonly TextBlock _status;

    private readonly WrapPanel _buttons = new( ) { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };

    internal ShortcutSettingsActions( BackgroundText text, Func<CancellationToken, Task<ShortcutSetup>> detect,
        Func<string?> configured, Func<Task<string?>> save )
    {
        _text = text;
        _detect = detect;
        _configured = configured;
        _save = save;
        _status = SettingsLayout.Note( text.ShortcutInitial );
        _status.Name = StatusName;
        _buttons.Children.Add( Button( ReadName, text.ReadShortcut, false ) );
        _buttons.Children.Add( Button( ApplyName, text.ApplyShortcut, true ) );
        View = new StackPanel { Spacing = CompanionTheme.Unit };
        View.Children.Add( _status );
        View.Children.Add( _buttons );
    }

    internal StackPanel View { get; }

    internal void Retext( BackgroundText text )
    {
        _text = text;
        _status.Text = text.ShortcutInitial;
        foreach ( var button in _buttons.Children.OfType<Button>( ) )
        {
            button.Content = button.Name == ReadName ? text.ReadShortcut : text.ApplyShortcut;
        }
    }

    private Button Button( string name, string caption, bool apply )
    {
        var button = new Button { Name = name, Content = caption, Theme = CompanionTheme.Kit.SecondaryButton };
        button.Click += async ( _, _ ) =>
        {
            await Run( apply );
            if ( button.IsEffectivelyVisible && TopLevel.GetTopLevel( View )?.FocusManager?.GetFocusedElement( ) is null )
            {
                button.Focus( );
            }
        };

        return button;
    }

    private async Task Run( bool apply )
    {
        _buttons.IsEnabled = false;
        try
        {
            using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( ActionTimeoutSeconds ) );
            if ( apply )
            {
                var failure = await _save( );
                if ( failure is not null )
                {
                    _status.Text = failure;

                    return;
                }
            }

            var setup = await _detect( deadline.Token );
            if ( setup.Backend == ShortcutBackend.Manual )
            {
                _status.Text = _text.ManualShortcut + "\n" + setup.ManualBinding;

                return;
            }

            if ( apply )
            {
                await setup.ApplyAsync( _configured( ), deadline.Token );
            }

            var read = await setup.ReadAsync( deadline.Token );
            _status.Text = Readback( read );
            if ( apply && setup.Backend == ShortcutBackend.Portal )
            {
                _status.Text += "\n" + _text.PortalShortcut;
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _status.Text = error is ShortcutLauncherUnavailableException ? _text.ShortcutLauncherMissing : _text.ShortcutFailed;
            await Console.Error.WriteLineAsync( error.ToString( ) );
        }
        finally
        {
            _buttons.IsEnabled = true;
        }
    }

    private string Readback( ShortcutReadback read )
    {
        if ( read.Observation is not { } observation )
        {
            return read.Binding ?? _text.ShortcutMissing;
        }

        if ( observation.State != ReceivedCommandsState.Available || observation.ToggleShortcut is not { } state )
        {
            return _text.ShortcutUnknown;
        }

        if ( state.Bound && !string.IsNullOrWhiteSpace( state.TriggerDescription ) )
        {
            return state.TriggerDescription;
        }

        if ( state.Registered )
        {
            return _text.ShortcutUnassigned;
        }

        return _text.ShortcutUnavailable + "\n" + state.Failure;
    }
}
