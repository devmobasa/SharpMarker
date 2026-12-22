using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator;

internal sealed class BackgroundPage : ISettingsPage
{
    private readonly IntegrationSetup _setup;

    private readonly BackgroundText _text;

    private readonly TextBlock _status;

    private readonly StackPanel _actions = new( ) { Spacing = 8 };

    /// <summary>
    /// The page manages the current user's service and desktop entry whichever profile Settings edits: systemd runs a user's units for
    /// that user, so a profile has no service of its own to set up.
    /// </summary>
    internal BackgroundPage( ConfiguratorText text, IntegrationSetup? setup = null, bool ownerBound = false, Action? openShortcuts = null )
    {
        _text = text.Background;
        _status = SettingsLayout.Note( _text.InitialStatus );
        _setup = setup ??
                 new IntegrationSetup( new AppPaths( ),
                     System.IO.Path.GetFullPath( System.IO.Path.Combine( AppContext.BaseDirectory, LocalNames.ParentDirectory ) ) );

        var page = SettingsLayout.Page( _text.Title, SettingsCatalog.SectionDescription( ConfiguratorSections.Background, text ) );
        _status.Name = BackgroundNames.Status;
        page.Children.Add( _status );
        Add( _text.Refresh, SetupAction.Status );
        Add( _text.InstallService, SetupAction.InstallService );
        Add( _text.InstallServiceOnly, SetupAction.InstallService, false );
        var remove = Add( _text.RemoveService, SetupAction.RemoveService );
        remove.IsEnabled = !ownerBound;
        if ( ownerBound )
        {
            ToolTip.SetTip( remove, text.Settings.AttachedServiceRemoval );
            page.Children.Add( SettingsLayout.Note( text.Settings.AttachedServiceRemoval ) );
        }

        Add( _text.InstallDesktop, SetupAction.InstallDesktopEntry );
        Add( _text.RemoveDesktop, SetupAction.RemoveDesktopEntry );
        if ( openShortcuts is not null )
        {
            var shortcuts = CreateButton( _text.OpenShortcuts, BackgroundNames.OpenShortcuts );
            shortcuts.Click += ( _, _ ) => openShortcuts( );

            _actions.Children.Add( shortcuts );
        }

        page.Children.Add( SettingsLayout.Card( _actions ) );
        page.Children.Add( SettingsLayout.Note( text.Settings.BackgroundNote ) );
        View = page;
        View.AttachedToVisualTree += async ( _, _ ) => await RunAsync( SetupAction.Status, true );
    }

    internal Control View { get; }

    Control ISettingsPage.View => View;

    private Button Add( string label, SetupAction action, bool enable = true )
    {
        var button = CreateButton( label, BackgroundNames.Action( action, enable ) );
        button.Click += async ( _, _ ) =>
        {
            await RunAsync( action, enable );
            if ( button.IsEffectivelyVisible &&
                 TopLevel
                     .GetTopLevel( View )
                     ?.FocusManager?.GetFocusedElement( ) is null )
            {
                button.Focus( );
            }
        };

        _actions.Children.Add( button );

        return button;
    }

    private static Button CreateButton( string label, string name ) => new( )
    {
        Name = name,
        Content = label,
        ContentTemplate = new FuncDataTemplate<string>( ( caption, _ ) => new TextBlock
        {
            Text = caption,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center
        } ),
        Theme = CompanionTheme.Kit.SecondaryButton,
        MinHeight = 4.5 * CompanionTheme.Unit,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };

    private async Task<string> ReadStatusAsync( )
    {
        var files = _text.FilesStatus( _text.FileStates[_setup.InspectFile( _setup.ServicePath )], _text.FileStates[_setup.InspectDesktopEntry( )] );
        try
        {
            var state = await _setup.ReadServiceAsync( );

            return _text.ServiceStatus( files, _text.ServiceState( state.Enabled ), _text.ServiceState( state.Active ) );
        }
        catch ( IOException error )
        {
            return _text.ServiceUnavailable( files, Failure( error ) );
        }
    }

    private string Failure( Exception error ) => error is SetupException setup ? _text.Failure( setup.Issue ) : error.Message;

    private async Task RunAsync( SetupAction action, bool enable )
    {
        if ( !_actions.IsEnabled )
        {
            return;
        }

        _actions.IsEnabled = false;
        _status.Text = _text.Working;
        try
        {
            // File publication and helper startup stay off the UI thread.
            var result = action == SetupAction.Status ? null : await Task.Run( ( ) => _setup.RunAsync( action, enable ) );
            var status = await Task.Run( ReadStatusAsync );
            _status.Text = result is null ? status : _text.ActionStatus( _text.Result( result ), status );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or InvalidOperationException or OperationCanceledException
            or PlatformNotSupportedException )
        {
            _status.Text = Failure( error );
        }
        finally
        {
            _actions.IsEnabled = true;
        }
    }
}

file static class LocalNames
{
    internal const string ParentDirectory = "..";
}
