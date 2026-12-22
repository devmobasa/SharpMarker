using Avalonia.Controls;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>A profile in a folder of its own, and Settings windows opened over it one after another, as separate runs would open them.</summary>
internal sealed class SettingsProfile : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-settings-profile-" );

    private readonly List<EditorWindow> _windows = [];

    /// <summary>The folder of the files is there, as after a first run.</summary>
    internal SettingsProfile( )
    {
        Paths = new( _root.FullName, _root.FullName, _root.FullName, _root.FullName );
        Directory.CreateDirectory( Path.GetDirectoryName( Paths.Styles )! );
    }

    internal AppPaths Paths { get; }

    /// <summary>The settings document of the window opened last.</summary>
    internal ConfigurationDocument Document { get; private set; } = null!;

    /// <summary>The style library document of the window opened last.</summary>
    internal StyleLibraryDocument Styles { get; private set; } = null!;

    internal string DraftPath => new SettingsDraftStore( Paths, Paths.Config ).FilePath;

    /// <summary>The starting pen thickness the settings file holds, which the tests edit.</summary>
    internal float SavedThickness => new ConfigurationStore( Paths ).Load( )
        .Config.Drawing.DefaultThickness;

    /// <summary>Opens Settings over the profile's files as the application does: loaded, with a draft offered when there is one.</summary>
    internal async Task<EditorWindow> OpenAsync( string? section = null, ConfiguratorText? text = null )
    {
        ListWindowsFonts( );
        Document = new( new( Paths ) );
        Styles = new( new( Paths.Styles ) );
        await Document.LoadAsync( );
        await Styles.LoadAsync( );
        var window = new EditorWindow( Document, text ?? ConfiguratorText.English, section: section, styles: Styles );
        await window.Saving.Draft.OpenAsync( new( Paths, Document.WritePath ) );
        window.Rebuild( );
        window.Show( );
        _windows.Add( window );
        await AboutWindowTests.Settle( );

        return window;
    }

    /// <summary>On Windows the application hands over the installed fonts before it loads. The generic families are always among them.</summary>
    private static void ListWindowsFonts( )
    {
        if ( OperatingSystem.IsWindows( ) && SystemFontCatalog.Ready is null or { Error: not null } )
        {
            SystemFontCatalog.SetWindowsFamilies( [] );
        }
    }

    internal void EditThickness( float value ) => Document.Update( config => WithThickness( config, value ) );

    /// <summary>Another program, such as the overlay, writes the settings file.</summary>
    internal void WriteOutside( Func<AppConfig, AppConfig> change )
    {
        var store = new ConfigurationStore( Paths );

        Assert.True( store.Save( change( store.Load( ).Config ) ).Success );
    }

    internal static AppConfig WithThickness( AppConfig config, float value ) =>
        config with { Drawing = config.Drawing with { DefaultThickness = value } };

    internal static async Task Until( Func<bool> ready )
    {
        for ( var attempt = 0; attempt < 1000 && !ready( ); attempt++ )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( ready( ) );
    }

    /// <summary>Presses a button of the save bar or its notice and waits for the read or save it starts.</summary>
    internal static async Task PressAsync( EditorWindow window, string name )
    {
        var button = AboutWindowTests.Find<Button>( window, name );
        Assert.True( button.IsEffectivelyVisible, name + " is hidden" );
        Assert.True( button.IsEffectivelyEnabled, name + " is disabled" );
        AboutWindowTests.Click( button );
        await Until( ( ) => AboutWindowTests.Find<Button>( window, EditorNames.Reload ).IsEnabled );
        await AboutWindowTests.Settle( );
    }

    internal static bool Shows( EditorWindow window, string name ) => AboutWindowTests.Find<Control>( window, name ).IsEffectivelyVisible;

    internal static string? Text( EditorWindow window, string name ) => AboutWindowTests.Find<TextBlock>( window, name ).Text;

    /// <summary>Closes the window without its question, as a killed process would leave the files.</summary>
    internal static void Abandon( EditorWindow window )
    {
        window.Saving.DiscardAndClose( );
        window.Close( );
    }

    public void Dispose( )
    {
        foreach ( var window in _windows.Where( window => window.IsVisible ) )
        {
            Abandon( window );
        }

        _root.Delete( true );
    }
}
