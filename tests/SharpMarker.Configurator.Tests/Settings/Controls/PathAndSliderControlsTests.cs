using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Tests;

/// <summary>The folder picker's Browse… button and the sliders with named stops, alone and on their pages.</summary>
public sealed class PathAndSliderControlsTests
{
    private static readonly string Home = HomePaths.Home( );

    [Theory]
    [InlineData( "/home/user/Pictures/Shots", "/home/user", "~/Pictures/Shots" )]
    [InlineData( "/home/user/", "/home/user", "~" )]
    [InlineData( "/home/user", "/home/user/", "~" )]
    [InlineData( "/home/username/x", "/home/user", "/home/username/x" )]
    [InlineData( "/srv/shots", "/home/user", "/srv/shots" )]
    [InlineData( "/anything", "", "/anything" )]
    public void APathUnderTheHomeDirectoryIsWrittenWithATilde( string path, string home, string expected )
    {
        Assert.Equal( expected, HomePaths.Abbreviate( path, home ) );
    }

    /// <summary>Text that names no usable path opens the dialog without a start folder rather than failing; a usable one is expanded.</summary>
    [Theory]
    [InlineData( "   " )]
    [InlineData( "a\0b" )]
    public void TextThatNamesNoUsablePathOpensTheDialogWithoutAStartFolder( string text )
    {
        Assert.Null( StorageFolderPicker.StartPath( text ) );
        Assert.Equal( Path.Combine( Home, "Shots" ), StorageFolderPicker.StartPath( "~/Shots" ) );
    }

    [AvaloniaFact]
    public async Task BrowseWritesTheChosenFolderAndKeepsTheTextEditable( )
    {
        var picker = new FakePicker( Path.Combine( Home, "Shots" ) );
        var typed = new List<string?>( );
        var field = new PathField( ConfiguratorText.English.Controls, "dir", "Screenshot directory",
            ( ) => picker, optional: false, null, typed.Add );
        var window = new Window { Content = field, Width = 500, Height = 200 };
        window.Show( );
        field.Show( "~/Pictures" );

        await field.BrowseAsync( );

        Assert.Equal( "~/Shots", field.Box.Text );
        Assert.Equal( ("Screenshot directory", "~/Pictures"), (picker.Title, picker.Start) );
        SettingsWindowTests.Type( field.Box, "/srv/other" );
        Assert.Equal( "/srv/other", typed[^1] );
        window.Close( );
    }

    /// <summary>A desktop without a file dialog says so beside the box, where the path can still be typed, instead of doing nothing.</summary>
    [AvaloniaTheory]
    [InlineData( null )]
    [InlineData( "default.wayscriber" )]
    public async Task BrowseSaysWhenTheDesktopHasNoFileDialog( string? suggestedFile )
    {
        var field = new PathField( ConfiguratorText.English.Controls, "dir", "Screenshot directory",
            ( ) => new FakePicker( null ) { Available = false }, optional: false, null, _ => { }, suggestedFile );
        var window = new Window { Content = field, Width = 500, Height = 200 };
        window.Show( );

        await field.BrowseAsync( );

        Assert.Equal( ["This desktop has no file dialog. Type the path instead."], DataValidationErrors.GetErrors( field.Box )!.Cast<string>( ) );
        Assert.True( field.Box.IsFocused );
        SettingsWindowTests.Type( field.Box, "/srv/other" );
        Assert.False( DataValidationErrors.GetHasErrors( field.Box ) );
        window.Close( );
    }

    [AvaloniaFact]
    public async Task ACancelledDialogLeavesThePathAlone( )
    {
        var field = new PathField( ConfiguratorText.English.Controls, "dir", "Screenshot directory",
            ( ) => new FakePicker( null ), optional: false, null, _ => { } );
        field.Show( "~/Pictures" );

        await field.BrowseAsync( );

        Assert.Equal( "~/Pictures", field.Box.Text );
    }

    [AvaloniaFact]
    public async Task APathOutsideTheHomeDirectoryIsWrittenAsItIs( )
    {
        var field = new PathField( ConfiguratorText.English.Controls, "dir", "Screenshot directory",
            ( ) => new FakePicker( "/srv/shots" ), optional: false, null, _ => { } );

        await field.BrowseAsync( );

        Assert.Equal( "/srv/shots", field.Box.Text );
    }

    [AvaloniaFact]
    public async Task TheCaptureAndSessionPagesBrowseThroughTheWindowsPicker( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var picker = new FakePicker( Path.Combine( Home, "Screens" ) );
            window.FolderPicker = picker;
            EditorTests.SelectSection( window, "capture" );
            var browse = AboutWindowTests.Find<Button>( window, FieldNames.Of( "capture", "screenshotDirectory" ) + PathField.BrowseSuffix );
            Assert.Equal( "Browse…", browse.Content );
            Assert.Equal( "Browse for screenshot directory", AutomationProperties.GetName( browse ) );

            AboutWindowTests.Click( browse );
            await AboutWindowTests.Settle( );

            Assert.Equal( "~/Screens", document.Config.Capture.ScreenshotDirectory );
            Assert.Null( picker.SuggestedFile );
            Assert.Equal( "~/Screens", AboutWindowTests.Find<TextBox>( window, FieldNames.Of( "capture", "screenshotDirectory" ) ).Text );

            EditorTests.SelectSection( window, "session" );
            picker.Chosen = Path.Combine( Home, "work", "my.wayscriber" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Of( SettingNames.Session, "path" ) + PathField.BrowseSuffix ) );
            await AboutWindowTests.Settle( );

            Assert.Equal( "~/work/my.wayscriber", document.Config.Session.Path );
            Assert.Equal( "default.wayscriber", picker.SuggestedFile );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingNames.Session, "path" ) ) ) );
            Assert.Null( document.Config.Session.Path );
            Assert.Equal( "", AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingNames.Session, "path" ) ).Text );
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task WindowsDefaultSessionPickerReportsTheLocationAndValidatesBeforeSaving( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var directory = Directory.CreateTempSubdirectory( "windows-session-settings-" );
        try
        {
            var paths = AppPaths.ForProfile( directory.FullName );
            var store = new ConfigurationStore( paths );
            var document = new ConfigurationDocument( store );
            await document.LoadAsync( );
            var field = FieldNames.Of( SettingNames.Session, "path" );
            var picker = new FakePicker( null );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped, section: SettingNames.Session,
                field: new( SettingNames.Session, "path" ), windowsPreview: true )
            {
                FolderPicker = picker
            };
            window.Show( );
            try
            {
                var box = AboutWindowTests.Find<TextBox>( window, field );
                var browse = AboutWindowTests.Find<Button>( window, field + PathField.BrowseSuffix );
                var location = AboutWindowTests.Find<TextBlock>( window, $"{field}_location" );
                var save = AboutWindowTests.Find<Button>( window, EditorNames.Save );
                var status = AboutWindowTests.Find<TextBlock>( window, EditorNames.SaveDetail );
                await WaitForAsync( ( ) => location.Text?.Contains( paths.DefaultSession, StringComparison.OrdinalIgnoreCase ) == true );
                AboutWindowTests.Click( browse );
                Assert.Equal( string.Empty, box.Text );
                Assert.Equal( paths.DefaultSession, picker.Start, ignoreCase: true );

                var selected = Path.Combine( directory.FullName, "Working.wayscriber" );
                picker.Chosen = selected;
                AboutWindowTests.Click( browse );
                await WaitForAsync( ( ) => location.Text?.Contains( selected, StringComparison.OrdinalIgnoreCase ) == true );
                using ( var held = SessionStore.TryAcquireOwnership( selected ) )
                {
                    Assert.NotNull( held );
                    AboutWindowTests.Click( save );
                    await WaitForAsync( ( ) => status.Text?.Contains( "busy", StringComparison.OrdinalIgnoreCase ) == true );
                    Assert.Null( store.Load( ).Config.Session.Path );
                }

                SettingsWindowTests.Type( box, "relative.wayscriber" );
                AboutWindowTests.Click( save );
                await WaitForAsync( ( ) => status.Text?.Contains( "fully qualified", StringComparison.OrdinalIgnoreCase ) == true );
                Assert.Null( store.Load( ).Config.Session.Path );

                AboutWindowTests.Click( browse );
                AboutWindowTests.Click( save );
                await WaitForAsync( ( ) => document.SavedConfig.Session.Path is not null );
                Assert.Equal( selected, WindowsSessionPath.Resolve( paths, store.Load( ).Config.Session.Path ), ignoreCase: true );
                Assert.False( File.Exists( selected ) );
            }
            finally
            {
                await window.DrainSaveForOwnerExitAsync( );
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    /// <summary>
    /// The preview that opened Settings keeps the live lease of the session file it started with until it quits, and reports that file on the
    /// owner pipe. Going back to it after saving another location saves while the newest report names it, and is refused as busy once the
    /// preview withdraws the report; a file another instance holds is refused all along.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task WindowsSettingsGoesBackToTheSessionFileThePreviewReportsItHolds( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var directory = Directory.CreateTempSubdirectory( "windows-session-owner-" );
        try
        {
            var paths = AppPaths.ForProfile( directory.FullName );
            var store = new ConfigurationStore( paths );
            var document = new ConfigurationDocument( store );
            await document.LoadAsync( );
            var started = WindowsSessionPath.Resolve( paths, null );
            using var preview = SessionStore.TryAcquireOwnership( started );
            Assert.NotNull( preview );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped, ownerBound: true,
                section: SettingNames.Session, field: new( SettingNames.Session, "path" ), windowsPreview: true );
            window.Show( );
            try
            {
                window.MonitorSettings.Update( WindowsEditorTests.HeldReport( started ) );
                var box = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingNames.Session, "path" ) );
                var save = AboutWindowTests.Find<Button>( window, EditorNames.Save );
                var status = AboutWindowTests.Find<TextBlock>( window, EditorNames.SaveDetail );
                var chosen = Path.Combine( directory.FullName, "Working.wayscriber" );
                SettingsWindowTests.Type( box, chosen );
                AboutWindowTests.Click( save );
                await WaitForAsync( ( ) => document.SavedConfig.Session.Path is not null && !document.Dirty );

                var other = Path.Combine( directory.FullName, "Other.wayscriber" );
                using ( var held = SessionStore.TryAcquireOwnership( other ) )
                {
                    Assert.NotNull( held );
                    SettingsWindowTests.Type( box, other );
                    AboutWindowTests.Click( save );
                    await WaitForAsync( ( ) => status.Text?.Contains( "busy", StringComparison.OrdinalIgnoreCase ) == true );
                    Assert.Equal( chosen, store.Load( ).Config.Session.Path );
                }

                SettingsWindowTests.Type( box, "" );
                AboutWindowTests.Click( save );
                await WaitForAsync( ( ) => document.SavedConfig.Session.Path is null && !document.Dirty );
                Assert.Null( store.Load( ).Config.Session.Path );

                SettingsWindowTests.Type( box, chosen );
                AboutWindowTests.Click( save );
                await WaitForAsync( ( ) => document.SavedConfig.Session.Path is not null && !document.Dirty );
                window.MonitorSettings.Update( WindowsEditorTests.HeldReport( null ) );
                SettingsWindowTests.Type( box, "" );
                AboutWindowTests.Click( save );
                await WaitForAsync( ( ) => status.Text?.Contains( "busy", StringComparison.OrdinalIgnoreCase ) == true );
                Assert.Equal( chosen, store.Load( ).Config.Session.Path );
            }
            finally
            {
                await window.DrainSaveForOwnerExitAsync( );
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }

    internal static async Task WaitForAsync( Func<bool> condition )
    {
        using var limit = new CancellationTokenSource( TimeSpan.FromSeconds( 5 ) );
        while ( !condition( ) )
        {
            await Task.Delay( 20, limit.Token );
        }
    }

    [AvaloniaFact]
    public async Task TheSmoothingSliderNamesItsStopsAndTheArrowKeysStepIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Drawing, "smoothingPasses" );
            var slider = AboutWindowTests.Find<Slider>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "smoothingPasses" ) );
            var value = AboutWindowTests.Find<TextBlock>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "smoothingPasses" ) + SliderField.ValueSuffix );
            Assert.Equal( (0, 6, 3), (slider.Minimum, slider.Maximum, slider.Value) );
            Assert.Equal( "Medium", value.Text );

            slider.Value = 0;
            Assert.Equal( (0, "Off"), (document.Config.Drawing.SmoothingPasses, value.Text) );

            slider.Value = 6;
            Assert.Equal( (6, "Maximum"), (document.Config.Drawing.SmoothingPasses, value.Text) );

            Assert.True( slider.Focus( NavigationMethod.Tab ) );
            window.KeyPress( Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null );
            Assert.Equal( (5, "Stronger"), (document.Config.Drawing.SmoothingPasses, value.Text) );

            window.KeyPress( Key.Home, RawInputModifiers.None, PhysicalKey.Home, null );
            Assert.Equal( 0, document.Config.Drawing.SmoothingPasses );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheRecognitionSliderRunsFromPreciseToVeryForgivingAndAResetRefreshesIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var slider = AboutWindowTests.Find<Slider>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "recognitionSensitivity" ) );
            var value = AboutWindowTests.Find<TextBlock>( window,
                FieldNames.Of( SettingsCatalogNames.Drawing, "recognitionSensitivity" ) + SliderField.ValueSuffix );

            Assert.Equal( (0, 4, 3, "Forgiving"), (slider.Minimum, slider.Maximum, slider.Value, value.Text) );

            slider.Value = 4;
            Assert.Equal( "Very forgiving", value.Text );
            slider.Value = 0;
            Assert.Equal( ("Precise", 0), (value.Text, document.Config.Drawing.RecognitionSensitivity) );

            AboutWindowTests.Click(
                AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "recognitionSensitivity" ) ) ) );

            Assert.Equal( (3, "Forgiving"), (slider.Value, value.Text) );
            Assert.Equal( "Recognition sensitivity", AutomationProperties.GetName( slider ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheToolbarPositionsAreSlidersInPercentOverTheStoredFraction( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Toolbar, "positionX" );
            var x = AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) );
            var y = AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionY" ) );
            Assert.Equal( (0, 100, 50, 0), (x.Minimum, x.Maximum, x.Value, y.Value) );
            Assert.Equal( "50 %", AboutWindowTests.Find<TextBlock>( window,
                FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) + SliderField.ValueSuffix ).Text );

            x.Value = 25;
            y.Value = 100;

            Assert.Equal( (0.25f, 1f), (document.Config.Toolbar.PositionX, document.Config.Toolbar.PositionY) );
            Assert.Equal( "25 %", AboutWindowTests.Find<TextBlock>( window,
                FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) + SliderField.ValueSuffix ).Text );

            Assert.True( x.Focus( NavigationMethod.Tab ) );
            window.KeyPress( Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null );
            Assert.Equal( 0.26f, document.Config.Toolbar.PositionX );

            document.Update( config => config with { Toolbar = config.Toolbar with { PositionX = 0.8f } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.Equal( 80, AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) ).Value, 0.001 );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) ) ) );
            Assert.Equal( 50, AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) ).Value, 0.001 );
            Assert.Equal( "Reset to default: 50 %", ( string ) ToolTip.GetTip( AboutWindowTests.Find<Button>( window,
                FieldNames.Reset( FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) ) ) )! );

            await Task.CompletedTask;
        } );
    }

    private sealed class FakePicker( string? chosen ) : IFolderPicker
    {
        internal bool Available { get; init; } = true;

        internal string? Chosen { get; set; } = chosen;

        internal string? Title { get; private set; }

        internal string? Start { get; private set; }

        internal string? SuggestedFile { get; private set; }

        public bool IsAvailable( Control owner, bool file ) => Available;

        public Task<string?> PickFileAsync( Control owner, string title, string? start, string suggestedName )
        {
            SuggestedFile = suggestedName;

            return PickAsync( owner, title, start );
        }

        public Task<string?> PickAsync( Control owner, string title, string? start )
        {
            Title = title;
            Start = start;

            return Task.FromResult( Chosen );
        }
    }
}
