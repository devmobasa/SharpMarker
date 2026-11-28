using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The companion's About branch. It shows one window for a build snapshot and opens no configuration or files.</summary>
/// <param name="ownerPipe">An owner launched this window and outlives it, so the window hands its clipboard text back.</param>
/// <param name="update">The newer release the owner's update check found, which the window offers.</param>
internal sealed class AboutApplication( BuildInfo build, PickerOwner owner, bool ownerPipe, ConfiguratorText text, AboutUpdate? update = null ) : Application
{
    public override void Initialize( )
    {
        ConfiguratorLanguage.ApplyCulture( text.Language );
        Styles.Add( new FluentTheme( ) );
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted( )
    {
        if ( ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop )
        {
            if ( owner.Ended )
            {
                desktop.Shutdown( 1 );

                return;
            }

            var window = new AboutWindow( build, text, update )
            {
                HandOff = ownerPipe ? copied => CompanionHost.Emit( new PngPickerMessage.ClipboardHandoff( copied ) ) : null
            };
            window.Opened += ( _, _ ) => CompanionHost.Emit( new PngPickerMessage.Ready( ) );
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted( );
    }
}
