using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Themes.Fluent;
using SharpMarker.Config;
using SharpMarker.Foundation;

namespace SharpMarker.Configurator;

/// <summary>The file picker companion: an invisible window that opens the desktop's file chooser once and reports the choice.</summary>
internal sealed class PickerApp( PickerOwner owner, bool session, ConfiguratorText text ) : Application
{
    public override void Initialize( )
    {
        ConfiguratorLanguage.ApplyCulture( text.Language );
        Styles.Add( new FluentTheme( ) );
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

            var window = CreateWindow( );

            window.Opened += async ( _, _ ) =>
            {
                await ChooseAsync( window.StorageProvider )
                    .ConfigureAwait( true );

                desktop.Shutdown( );
            };

            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted( );
    }

    internal Window CreateWindow( ) => new( )
    {
        Title = session ? text.Companion.SessionPickerTitle : text.Companion.ImagePickerTitle,
        Width = 1,
        Height = 1,
        Opacity = 0,
        ShowInTaskbar = false,
        WindowDecorations = WindowDecorations.None
    };

    internal Task ChooseAsync( IStorageProvider storage ) => ChooseAsync( storage, session, text.Companion );

    private static async Task ChooseAsync( IStorageProvider storage, bool session, CompanionText text )
    {
        CompanionHost.Emit( new PngPickerMessage.Ready( ) );
        try
        {
            var files = await storage
                .OpenFilePickerAsync( new FilePickerOpenOptions
                {
                    Title = session ? text.OpenSession : text.ChooseImage,
                    AllowMultiple = false,
                    FileTypeFilter =
                    [
                        new FilePickerFileType( session ? text.SessionFilter : text.ImageFilter )
                        {
                            Patterns = session ? ["*.wayscriber"] : ["*.png", "*.jpg", "*.jpeg"],
                            MimeTypes = session
                                ? [PickerFormats.ApplicationOctetStream]
                                : [LocalNames.ImagePng, PickerFormats.ImageJpeg]
                        }
                    ]
                } )
                .ConfigureAwait( true );

            if ( files.Count == 0 )
            {
                CompanionHost.Emit( new PngPickerMessage.Cancelled( ) );

                return;
            }

            if ( files.Count != 1 )
            {
                foreach ( var file in files )
                {
                    file.Dispose( );
                }

                CompanionHost.Emit( new PngPickerMessage.Failed( text.ChooseOneFile ) );

                return;
            }

            using var selected = files[0];
            CompanionHost.Emit( selected.TryGetLocalPath( ) is { } path
                ? new PngPickerMessage.Selected( path, selected.Name )
                : new PngPickerMessage.Failed( text.NonLocalFile ) );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            CompanionHost.Emit( new PngPickerMessage.Failed( error.Message ) );
        }
    }
}

file static class LocalNames
{
    internal const string ImagePng = "image/png";
}
