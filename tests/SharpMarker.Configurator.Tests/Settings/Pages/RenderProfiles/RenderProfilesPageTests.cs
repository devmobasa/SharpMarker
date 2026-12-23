using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class RenderProfilesPageTests
{
    [AvaloniaFact]
    public async Task TargetSwitchesAndProfileFieldsAcceptKeyboardAndPointerInput( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var canvas = AboutWindowTests.Find<CheckBox>( window, "renderProfiles_applyToCanvas" );
            var active = AboutWindowTests.Find<ComboBox>( window, "renderProfiles_active" );
            canvas.Focus( NavigationMethod.Tab );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.False( document.Config.RenderProfiles.ApplyToCanvas );

            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Equal( "reset_renderProfiles_applyToCanvas", Assert.IsType<Button>( window.FocusManager!.GetFocusedElement( ) ).Name );
            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Same( active, window.FocusManager!.GetFocusedElement( ) );
            var ui = AboutWindowTests.Find<CheckBox>( window, "renderProfiles_applyToUi" );
            var center = ui.TranslatePoint( new Avalonia.Point( ui.Bounds.Width / 2, ui.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( center, MouseButton.Left );
            window.MouseUp( center, MouseButton.Left );
            Assert.True( document.Config.RenderProfiles.ApplyToUi );

            var add = AboutWindowTests.Find<Button>( window, "profile_add" );
            add.Focus( NavigationMethod.Tab );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.KeyRelease( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            Assert.Single( document.Config.RenderProfiles.Profiles );
            window.UpdateLayout( );
            var name = AboutWindowTests.Find<TextBox>( window, "profile_0_name" );
            name.BringIntoView( );
            window.UpdateLayout( );
            var position = name.TranslatePoint( new Avalonia.Point( name.Bounds.Width / 2, name.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( position, MouseButton.Left );
            window.MouseUp( position, MouseButton.Left );
            name.SelectAll( );
            window.KeyTextInput( "Ocean" );
            Assert.Equal( "Ocean", document.Config.RenderProfiles.Profiles[0].Name );
            await Task.CompletedTask;
        }, section: "renderProfiles" );
    }

    [AvaloniaFact]
    public async Task CardsKeepInvalidDraftsAndSaveEditsMappingsAndOptions( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "renderProfiles" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
            var id = AboutWindowTests.Find<TextBox>( window, "profile_0_id" );
            SettingsWindowTests.Type( id, "print" );
            Assert.Equal( "profile_1", document.Config.RenderProfiles.Profiles[0].Id );
            Assert.Contains( "nonempty ID", AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text, StringComparison.Ordinal );

            SettingsWindowTests.Type( id, "ocean" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_0_name" ), "Ocean" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_addMapping" ) );
            var to = AboutWindowTests.Find<ColorField>( window, "profile_0_0_to" ).HexBox;
            SettingsWindowTests.Type( to, "blue" );
            Assert.Equal( "#0000FF", document.Config.RenderProfiles.Profiles[0].Mappings[0].To );
            Assert.Equal( "Mappings need exact RGB colours, such as #FF0000", AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text );
            SettingsWindowTests.Type( to, "#00FF00" );
            Assert.Equal( "#00FF00", document.Config.RenderProfiles.Profiles[0].Mappings[0].To );
            Assert.Null( AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text );
            var card = AboutWindowTests.Find<Border>( window, "profile_0_" );
            var strip = Assert.Single( card.GetVisualDescendants( ).OfType<ColorSwatchStrip>( ) );
            var swatch = Assert.IsType<Border>( Assert.Single( strip.Children ) );
            Assert.Equal( Colors.Lime, Assert.IsAssignableFrom<ISolidColorBrush>( swatch.Background ).Color );

            var active = AboutWindowTests.Find<ComboBox>( window, "renderProfiles_active" );
            active.SelectedIndex = 3;
            Assert.Equal( "ocean", document.Config.RenderProfiles.Active );
            AboutWindowTests.Find<CheckBox>( window, "renderProfiles_applyToCanvas" ).IsChecked = false;
            AboutWindowTests.Find<CheckBox>( window, "renderProfiles_applyToUi" ).IsChecked = true;
            AboutWindowTests.Find<ComboBox>( window, "renderProfiles_export" ).SelectedItem = RenderProfileExport.Profile;
            AboutWindowTests.Find<ComboBox>( window, "renderProfiles_exportProfile" ).SelectedIndex = 1;
            Assert.False( document.Config.RenderProfiles.ApplyToCanvas );
            Assert.True( document.Config.RenderProfiles.ApplyToUi );
            Assert.Equal( "print", document.Config.RenderProfiles.ExportProfile );
            Assert.True( await document.SaveAsync( ) );
            Assert.True( await document.ReloadAsync( ) );
            Assert.Equal( "ocean", document.Config.RenderProfiles.Active );
            Assert.Equal( "Ocean", document.Config.RenderProfiles.Profiles[0].Name );

            window.Rebuild( );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_remove" ) );
            Assert.Single( document.Config.RenderProfiles.Profiles );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_remove_confirm" ) );
            Assert.Empty( document.Config.RenderProfiles.Profiles );
            Assert.Equal( "normal", document.Config.RenderProfiles.Active );
        } );
    }

    /// <summary>
    /// A card's text boxes report their text a moment after the card is built. A reload that takes a renamed profile from the file
    /// retires the card before those reports run, and they run before the window has rebuilt: they must not write the card's draft back
    /// over what the file holds.
    /// </summary>
    [AvaloniaFact]
    public async Task ACardRetiredByAReloadCannotWriteItsDraftBack( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var profile = new RenderProfileConfig { Id = "ocean", Name = "Ocean" };
            document.Update( config => config with { RenderProfiles = config.RenderProfiles with { Profiles = [profile] } } );
            Assert.True( await document.SaveAsync( ) );
            var renamed = document.Config with
            {
                RenderProfiles = document.Config.RenderProfiles with { Profiles = [profile with { Name = "Lagoon" }] }
            };

            Assert.True( new ConfigurationStore( paths ).Save( renamed ).Success );

            // The card is built holding the saved name, and its text boxes still owe their reports while the file is read again.
            window.Rebuild( );
            var reload = document.ReloadAsync( );
            Assert.True( SpinWait.SpinUntil( ( ) => reload.IsCompleted, TimeSpan.FromSeconds( 30 ) ) );
            Assert.True( await reload );
            Dispatcher.UIThread.RunJobs( );
            window.Rebuild( );
            Dispatcher.UIThread.RunJobs( );

            Assert.Equal( "Lagoon", document.Config.RenderProfiles.Profiles[0].Name );
            Assert.Equal( "Lagoon", AboutWindowTests.Find<TextBox>( window, "profile_0_name" ).Text );
            Assert.False( document.Dirty );
        }, section: RenderProfileNames.Section );
    }

    /// <summary>
    /// "Remove profile?" is one of the window's questions, as every question that asks before it acts is: Escape takes it back, and so does
    /// leaving the page, even though the page is kept and shown again.
    /// </summary>
    [AvaloniaFact]
    public async Task RemoveProfileIsTakenBackByEscapeAndByLeavingThePage( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var profile = new RenderProfileConfig { Id = "ocean", Name = "Ocean" };
            document.Update( config => config with { RenderProfiles = config.RenderProfiles with { Profiles = [profile] } } );
            window.Rebuild( );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_remove" ) );
            Assert.True( IsAskingToRemove( window ) );
            window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
            Assert.False( IsAskingToRemove( window ) );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_remove" ) );
            EditorTests.SelectSection( window, SettingsCatalogNames.Capture );
            EditorTests.SelectSection( window, RenderProfileNames.Section );
            Assert.False( IsAskingToRemove( window ) );
            Assert.Single( document.Config.RenderProfiles.Profiles );
            await Task.CompletedTask;
        }, section: RenderProfileNames.Section );
    }

    [AvaloniaFact]
    public async Task ABuiltInProfileOffersOnlyDuplicate( )
    {
        await SettingsWindowTests.With( ( window, _, _ ) =>
        {
            var card = AboutWindowTests.Find<Button>( window, "profile_duplicate_print" ).FindAncestorOfType<Border>( )!;
            var button = Assert.Single( card.GetVisualDescendants( ).OfType<Button>( ), item => item is not RadioButton );
            Assert.Equal( "Duplicate", button.Content );

            return Task.CompletedTask;
        }, section: RenderProfileNames.Section );
    }

    /// <summary>
    /// Undo puts the profile back where it was and as the starting and export profile, and keeps what was changed since: another setting
    /// of the section and an added profile.
    /// </summary>
    [AvaloniaFact]
    public async Task UndoPutsADeletedProfileBackAndKeepsLaterEdits( )
    {
        await SettingsWindowTests.With( ( window, document, _ ) =>
        {
            ShowProfiles( window, document, "ocean", "lagoon" );
            document.Update( config => config with { RenderProfiles = config.RenderProfiles with { Active = "ocean", ExportProfile = "ocean" } } );
            window.Rebuild( );

            Delete( window, 0 );
            Assert.Equal( "normal", document.Config.RenderProfiles.Active );
            AboutWindowTests.Find<CheckBox>( window, "renderProfiles_applyToUi" ).IsChecked = true;
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0__undo" ) );

            var profiles = document.Config.RenderProfiles;
            Assert.Equal( ["ocean", "lagoon", "profile_1"], profiles.Profiles.Select( profile => profile.Id ) );
            Assert.True( profiles.ApplyToUi );
            Assert.Equal( ("ocean", "ocean"), (profiles.Active, profiles.ExportProfile) );
            Assert.True( AboutWindowTests.Find<Border>( window, "profile_0_" ).IsEffectivelyVisible );

            return Task.CompletedTask;
        }, section: RenderProfileNames.Section );
    }

    [AvaloniaFact]
    public async Task UndoGivesAProfileAFreeIdWhenAnotherHasTakenItsOwn( )
    {
        await SettingsWindowTests.With( ( window, document, _ ) =>
        {
            ShowProfiles( window, document, "ocean", "lagoon" );
            Delete( window, 0 );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_1_id" ), "ocean" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0__undo" ) );

            Assert.Equal( [("ocean-copy", "ocean name"), ("ocean", "lagoon name")],
                document.Config.RenderProfiles.Profiles.Select( profile => (profile.Id, profile.Name) ) );

            Assert.Equal( "ocean-copy", AboutWindowTests.Find<TextBox>( window, "profile_2_id" ).Text );

            return Task.CompletedTask;
        }, section: RenderProfileNames.Section );
    }

    private static void ShowProfiles( EditorWindow window, ConfigurationDocument document, params string[] ids )
    {
        var profiles = ids
            .Select( id => new RenderProfileConfig { Id = id, Name = id + " name" } )
            .ToImmutableArray( );

        document.Update( config => config with { RenderProfiles = config.RenderProfiles with { Profiles = profiles } } );
        window.Rebuild( );
    }

    private static void Delete( Window window, int card )
    {
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, $"profile_{card}_remove" ) );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, $"profile_{card}_remove_confirm" ) );
    }

    private static bool IsAskingToRemove( Window window ) => AboutWindowTests.Find<Button>( window, "profile_0_remove_confirm" ).IsEffectivelyVisible;
}
