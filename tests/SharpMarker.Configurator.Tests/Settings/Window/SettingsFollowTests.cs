using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;
using static SharpMarker.Configurator.Tests.SettingsProfile;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The overlay and other programs write the settings file and the style library while Settings is open. With nothing unsaved the pages follow
/// them; with edits the notice says at once that a save would find another file.
/// </summary>
public sealed class SettingsFollowTests
{
    private static readonly string Thickness = FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" );

    [AvaloniaFact]
    public async Task WithNothingUnsavedThePagesFollowBothFiles( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( SettingsCatalogNames.Drawing );
        await using var follower = Follow( profile, window );

        profile.WriteOutside( config => WithThickness( config, 9 ) );
        await Until( ( ) => AboutWindowTests.Find<NumericUpDown>( window, Thickness ).Value == 9 );
        WritePaletteOutside( profile );
        await Until( ( ) => profile.Styles.Library.Palettes[^1].Name == "Outside" );
        await AboutWindowTests.Settle( );

        Assert.False( Shows( window, EditorNames.SaveNotice ) );
        Assert.False( window.Saving.IsDirty );
        Assert.True( AboutWindowTests.Find<NumericUpDown>( window, Thickness ).IsEffectivelyEnabled );
    }

    [AvaloniaFact]
    public async Task WithEditsTheNoticeSaysAtOnceThatTheFileChanged( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );
        await using var follower = Follow( profile, window );
        profile.EditThickness( 17 );
        window.Rebuild( );

        profile.WriteOutside( config => WithThickness( config, 9 ) );
        await Until( ( ) => Shows( window, EditorNames.Conflict + EditorNames.ReplaceSuffix ) );

        Assert.Contains( "changed on disk", Text( window, EditorNames.SaveNotice )!, StringComparison.Ordinal );
        Assert.Equal( 17, profile.Document.Config.Drawing.DefaultThickness );
        await PressAsync( window, EditorNames.Conflict + EditorNames.DiscardSuffix );
        Assert.Equal( 9, profile.Document.Config.Drawing.DefaultThickness );
        Assert.False( Shows( window, EditorNames.SaveNotice ) );
    }

    [AvaloniaFact]
    public async Task TheFocusedSettingKeepsTheFocusWhenThePagesFollow( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( SettingsCatalogNames.Drawing );
        var before = AboutWindowTests.Find<NumericUpDown>( window, Thickness );
        Assert.True( SettingFocus.Focus( before ) );
        profile.WriteOutside( config => WithThickness( config, 9 ) );

        await window.Saving.FoundConfigAsync( OnDisk( profile ) );

        var after = AboutWindowTests.Find<NumericUpDown>( window, Thickness );
        Assert.NotSame( before, after );
        Assert.True( after.IsKeyboardFocusWithin );
    }

    /// <summary>The watch reports what Settings itself saved as well; building the pages again for it would take the user's place away.</summary>
    [AvaloniaFact]
    public async Task ItsOwnSaveBuildsNothingAgain( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        window.Rebuild( );
        await PressAsync( window, EditorNames.Save );
        var builds = window.Builds;
        var loads = profile.Document.Loads;

        await window.Saving.FoundConfigAsync( OnDisk( profile ) );

        Assert.Equal( (builds, loads), (window.Builds, profile.Document.Loads) );
    }

    [AvaloniaFact]
    public async Task AChangeFoundDuringASaveIsFollowedAfterIt( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );
        profile.Styles.Update( library => library with { Palettes = library.Palettes.Add( new( "Mine", [new Rgba( 1, 2, 3 )] ) ) } );
        profile.WriteOutside( config => WithThickness( config, 9 ) );

        var saving = window.Saving.SaveAsync( new SaveRequest( ) );
        await window.Saving.FoundConfigAsync( OnDisk( profile ) );
        Assert.NotEqual( 9, profile.Document.Config.Drawing.DefaultThickness );
        Assert.True( await saving );

        await Until( ( ) => profile.Document.Config.Drawing.DefaultThickness == 9 );
        Assert.Equal( "Mine", profile.Styles.Library.Palettes[^1].Name );
    }

    private static SettingsFileFollower Follow( SettingsProfile profile, EditorWindow window ) =>
        new( new( profile.Paths ), new( profile.Paths.Styles ), window.Saving );

    private static SettingsVersion? OnDisk( SettingsProfile profile ) => new ConfigurationStore( profile.Paths ).Load( ).Version;

    private static void WritePaletteOutside( SettingsProfile profile )
    {
        var library = StyleLibrary.BuiltIns;
        var palettes = library.Palettes.Add( new( "Outside", [new Rgba( 1, 2, 3 )] ) );

        Assert.True( new StyleLibraryStore( profile.Paths.Styles ).Save( library with { Palettes = palettes } ).Success );
    }
}
