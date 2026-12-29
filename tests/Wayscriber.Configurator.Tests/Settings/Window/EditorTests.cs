using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using Wayscriber.Config;
using Wayscriber.Configurator;

[assembly: AvaloniaTestApplication( typeof( Wayscriber.Configurator.Tests.TestApplicationBuilder ) )]

namespace Wayscriber.Configurator.Tests;

/// <summary>Headless windows rendered by Skia, so tests can inspect real frames as the companion draws them.</summary>
public static class TestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp( )
    {
        var headless = new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false };

        return AppBuilder
            .Configure( ( ) => new TestApplication( headless ) )
            .With( new Avalonia.Media.FontManagerOptions
            {
                FontFallbacks = [new( ) { FontFamily = new Avalonia.Media.FontFamily( ChineseFontFixture.Family ) }]
            } )
            .UseSkia( )
            .UseHeadless( headless );
    }
}

/// <summary>The companion applications' theme: Fluent in its dark variant.</summary>
public sealed class TestApplication( AvaloniaHeadlessPlatformOptions headless ) : Application
{
    internal AvaloniaHeadlessPlatformOptions HeadlessOptions => headless;

    public override void Initialize( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            SystemFontCatalog.SetWindowsFamilies( [] );
        }

        ChineseFontFixture.AssertCatalogueCoverageOnce( );
        Styles.Add( new FluentTheme( ) );
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
    }
}

public sealed class EditorTests
{
    [AvaloniaFact]
    public async Task ARealDrawingControlEditsAndSavesThroughTheHeadlessDispatcher( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-editor-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            try
            {
                SelectSection( window, SettingsCatalogNames.Drawing );
                var thickness = window
                    .GetVisualDescendants( )
                    .OfType<NumericUpDown>( )
                    .Single( field => field.Name == FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );

                thickness.Value = 12;
                Assert.Equal( 12, document.Config.Drawing.DefaultThickness );
                Assert.True( document.Dirty );
                Assert.True( await document.SaveAsync( ) );
                Assert.Equal( 12, new ConfigurationStore( paths ).Load( )
                    .Config.Drawing.DefaultThickness );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task DirtyCloseKeepsTheWindowAndOffersSaveDiscardOrContinue( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-editor-close-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var before = System.Text.Json.JsonSerializer.Serialize( document.Config, ConfigJson.Default.AppConfig );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            window.Rebuild( );
            window.UpdateLayout( );
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync( ( ) => { } );

            Assert.Equal( before, System.Text.Json.JsonSerializer.Serialize( document.Config, ConfigJson.Default.AppConfig ) );
            Assert.False( document.Dirty );
            Assert.Equal( 21, Sections( window )
                    .Items.OfType<ListBoxItem>( )
                    .Count( item => item.Tag is string ) );

            document.Update( config => config with { Performance = config.Performance with { PreferFractionalScaling = false } } );
            window.Close( );
            Assert.True( window.IsVisible );
            Assert.Contains( window
                .GetVisualDescendants( )
                .OfType<Button>( ), button => Equals( button.Content, "Discard and close" ) );

            Assert.True( await document.SaveAsync( ) );
            window.Close( );
            Assert.False( window.IsVisible );
            Assert.False( new ConfigurationStore( paths ).Load( )
                .Config.Performance.PreferFractionalScaling );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task ResetDefaultsIsAnExplicitUnsavedEdit( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-reset-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
            Assert.True( await document.SaveAsync( ) );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            window.UpdateLayout( );
            Assert.Single( window
                .GetVisualDescendants( )
                .OfType<Button>( ), button => Equals( button.Content, "Reset to defaults" ) );

            var reset = AboutWindowTests.Find<Button>( window, EditorNames.ResetAll );
            reset.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );
            Assert.Equal( 12, document.Config.Drawing.DefaultThickness );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.ResetAll + ResetPrompt.ConfirmSuffix ) );
            Assert.Equal( new AppConfig( ).Drawing.DefaultThickness, document.Config.Drawing.DefaultThickness );
            Assert.True( document.Dirty );
            Assert.Equal( 12, new ConfigurationStore( paths ).Load( )
                .Config.Drawing.DefaultThickness );

            Assert.True( await document.SaveAsync( ) );
            window.Close( );
            Assert.Equal( new AppConfig( ).Drawing.DefaultThickness, new ConfigurationStore( paths ).Load( )
                .Config.Drawing.DefaultThickness );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task NormalizedNumericFieldsShowTheValuesThatWillBeSaved( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-normalized-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            SelectSection( window, SettingsCatalogNames.Drawing );
            var controls = window
                .GetVisualDescendants( )
                .OfType<NumericUpDown>( )
                .ToDictionary( field => field.Name! );

            var thickness = controls[FieldNames.Of( "drawing", "defaultThickness" )];
            thickness.Value = 60;
            Assert.Equal( 50, document.Config.Drawing.DefaultThickness );
            Assert.Equal( 50m, thickness.Value );
            controls[FieldNames.Of( "drawing", "maxThickness" )].Value = 10;
            Assert.Equal( 10, document.Config.Drawing.DefaultThickness );
            Assert.Equal( 10m, thickness.Value );
            Assert.True( await document.SaveAsync( ) );
            window.Close( );
            Assert.Equal( 10, new ConfigurationStore( paths ).Load( )
                .Config.Drawing.DefaultThickness );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task ConflictOffersOverwriteThatPublishesRetainedEdits( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-conflict-actions-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            var document = new ConfigurationDocument( store );
            await document.LoadAsync( );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            var external = new ConfigurationStore( paths );
            Assert.True( external.Save( new AppConfig( ) with { Drawing = new DrawingConfig( ) with { DefaultThickness = 12 } } )
                .Success );

            Assert.False( await document.SaveAsync( ) );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            window.UpdateLayout( );
            var actions = window
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Where( button => button.IsVisible )
                .ToArray( );

            Assert.Contains( actions, button => Equals( button.Content, "Discard my edits and reload" ) );
            Assert.Single( actions, button => Equals( button.Content, "Replace the file with my version" ) );
            var overwrite = AboutWindowTests.Find<Button>( window, EditorNames.Conflict + EditorNames.ReplaceSuffix );
            overwrite.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );
            for ( var attempt = 0; attempt < 100 && document.Dirty; attempt++ )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.False( document.Dirty );
            Assert.Equal( 18, store.Load( )
                .Config.Drawing.DefaultThickness );

            window.Close( );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaTheory]
    [InlineData( "unknown.command" )]
    [InlineData( "input.draw-freehand" )]
    public async Task UnknownOrUnbindableBindingIsVisibleAndCanBeRemovedBeforeSaving( string id )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-unknown-binding-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Keybindings = config.Keybindings.Add( new( id ), ["Ctrl+Q"] ) } );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            SelectSection( window, ConfiguratorSections.Keybindings );
            var remove = Assert.Single( window
                .GetVisualDescendants( )
                .OfType<Button>( ), button => button.Name == "remove_" + id );

            remove.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );
            Assert.DoesNotContain( new CommandId( id ), document.Config.Keybindings.Keys );
            Assert.True( await document.SaveAsync( ) );
            window.Close( );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>The halo around ink is a choice of off, on and auto, as the configuration writes them, and a choice made is saved.</summary>
    [AvaloniaFact]
    public async Task TheStrokeHaloIsAChoiceOfOffOnAndAuto( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-halo-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            SelectSection( window, SettingsCatalogNames.Drawing );
            var halo = Assert.Single( window
                .GetVisualDescendants( )
                .OfType<ComboBox>( ), control => control.Name == FieldNames.Of( SettingsCatalogNames.Drawing, "strokeHalo" ) );

            Assert.Equal( ["off", "on", "auto"], halo.ItemsSource!.Cast<string>( ) );
            Assert.Equal( "off", halo.SelectedItem );

            halo.SelectedItem = "auto";

            Assert.Equal( StrokeHalo.Auto, document.Config.Drawing.StrokeHalo );
            Assert.True( await document.SaveAsync( ) );
            window.Close( );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task ExponentNumbersOpenAndActivationSignalUsesAChoiceControl( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-exponent-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Toolbar = config.Toolbar with { PositionX = 0.00001f } } );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.Equal( 0.00001, window
                .GetVisualDescendants( )
                .OfType<SliderField>( )
                .Single( control => control.Slider.Name == FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) )
                .Slider.Value / 100 );

            SelectSection( window, "daemon" );
            AboutWindowTests.Find<Expander>( window, "settings_card_daemon_advanced" ).IsExpanded = true;
            window.UpdateLayout( );
            var signal = Assert.Single( window
                .GetVisualDescendants( )
                .OfType<ComboBox>( ), control => control.Name == FieldNames.Of( "daemon", "activationSignal" ) );

            Assert.Equal( "SIGUSR1", signal.SelectedItem );
            signal.SelectedItem = "SIGUSR2";
            Assert.Equal( "SIGUSR2", document.Config.Daemon.ActivationSignal );
            Assert.True( await document.SaveAsync( ) );
            window.Close( );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task AboutOpensOneOwnedDialogAndUnsavedEditsSurviveIt( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-settings-about-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            try
            {
                SelectSection( window, SettingsCatalogNames.Drawing );
                var thickness = window
                    .GetVisualDescendants( )
                    .OfType<NumericUpDown>( )
                    .Single( field => field.Name == FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );

                thickness.Value = 12;
                Assert.True( document.Dirty );

                var about = Assert.Single( window
                    .GetVisualDescendants( )
                    .OfType<Button>( ), button => button.Name == EditorNames.About );

                about.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );
                about.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );

                var dialog = Assert.IsType<AboutWindow>( Assert.Single( window.OwnedWindows ) );
                Assert.Same( window, dialog.Owner );
                Assert.True( dialog.IsVisible );
                Assert.Equal( BuildInfo.Parse( CompanionLaunch.OwnBuild )
                    .Version, AboutWindowTests.Find<SelectableTextBlock>( dialog, AboutNames.Version )
                    .Text );

                dialog.Close( );
                Assert.Empty( window.OwnedWindows );
                Assert.True( document.Dirty );
                Assert.Equal( 12, document.Config.Drawing.DefaultThickness );
                Assert.Equal( 12m, thickness.Value );
                Assert.NotEqual( 12, new ConfigurationStore( paths ).Load( )
                    .Config.Drawing.DefaultThickness );

                about.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );
                var reopened = Assert.IsType<AboutWindow>( Assert.Single( window.OwnedWindows ) );
                Assert.NotSame( dialog, reopened );
                reopened.Close( );
            }
            finally
            {
                document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = new AppConfig( ).Drawing.DefaultThickness } } );
                Assert.True( await document.SaveAsync( ) );
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>The section list in the sidebar, which replaced the tab strip.</summary>
    internal static ListBox Sections( Window window ) =>
        window
            .GetVisualDescendants( )
            .OfType<ListBox>( )
            .Single( list => list.Name == EditorNames.SettingsSections );

    /// <summary>Selects a section by its stable id in the sidebar, as a click or arrow key would, and lays out its page.</summary>
    internal static void SelectSection( Window window, string section )
    {
        section = SettingsSections.PageOf( section );
        var sections = Sections( window );
        sections.SelectedItem = sections
            .Items.OfType<ListBoxItem>( )
            .Single( item => Equals( item.Tag, section ) );

        window.UpdateLayout( );
    }

    /// <summary>Selects a section and shows a setting as a person would before using it: its page's tab chosen and its card unfolded.</summary>
    internal static void OpenSetting( Window window, string section, string key )
    {
        SelectSection( window, section );
        var group = SettingsCatalog.Structure( section, key ).Group;
        if ( SettingsCatalog.TabOf( section, group ) is { } tab )
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, GeneratedSettingsPage.TabName( section, tab ) ) );
        }

        var card = StructureNames.CardPrefix + section + NameParts.Separator + group;
        if ( window.GetVisualDescendants( ).OfType<Expander>( ).SingleOrDefault( expander => expander.Name == card ) is { } folded )
        {
            folded.IsExpanded = true;
        }

        window.UpdateLayout( );
    }

    /// <summary>
    /// Shows each tab of a section's page in turn, or the page once when it has no tabs, and checks what shows, given the tab or none. The
    /// tab that was chosen is chosen again afterwards.
    /// </summary>
    internal static void ForEachTab( Window window, string section, Action<string?> check )
    {
        var tabs = SettingsCatalog.TabsOf( section );
        if ( tabs.IsEmpty )
        {
            check( null );

            return;
        }

        var chosen = tabs.First( tab => AboutWindowTests.Find<ToggleButton>( window, GeneratedSettingsPage.TabName( section, tab ) ).IsChecked == true );
        foreach ( var tab in tabs )
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, GeneratedSettingsPage.TabName( section, tab ) ) );
            window.UpdateLayout( );
            check( tab );
        }

        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, GeneratedSettingsPage.TabName( section, chosen ) ) );
        window.UpdateLayout( );
    }
}
