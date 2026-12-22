using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;
using static SharpMarker.Configurator.Tests.SettingsProfile;

namespace SharpMarker.Configurator.Tests;

/// <summary>Discard drops every unsaved edit in both files: it drops one at once, and asks before it drops more, on every page alike.</summary>
public sealed class DiscardTests
{
    private const string Question = EditorNames.Discard + ConfirmAction.QuestionSuffix;

    [AvaloniaTheory]
    [InlineData( SettingsCatalogNames.Drawing )]
    [InlineData( ConfiguratorSections.Keybindings )]
    [InlineData( RenderProfileNames.Section )]
    public async Task DiscardAsksOnceMoreThanOneChangeWouldBeLost( string section )
    {
        using var profile = new SettingsProfile( );
        var saved = profile.SavedThickness;
        var window = await profile.OpenAsync( section );
        profile.EditThickness( saved + 1 );
        profile.Document.Update( WithPenKey );
        window.Saving.Bar.Refresh( );

        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Discard ) );
        Assert.Equal( "Discard 2 unsaved changes?", Text( window, Question ) );
        Assert.True( profile.Document.Dirty );
        await PressAsync( window, EditorNames.Discard + ConfirmAction.ConfirmSuffix );

        Assert.False( profile.Document.Dirty );
        Assert.Equal( saved, profile.Document.Config.Drawing.DefaultThickness );
    }

    [AvaloniaTheory]
    [InlineData( SettingsCatalogNames.Drawing )]
    [InlineData( RenderProfileNames.Section )]
    public async Task DiscardDropsOneChangeAtOnce( string section )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( section );
        profile.EditThickness( profile.SavedThickness + 1 );
        window.Saving.Bar.Refresh( );

        await PressAsync( window, EditorNames.Discard );

        Assert.False( profile.Document.Dirty );
        Assert.False( Shows( window, Question ) );
    }

    /// <summary>A draft with a problem is on its card only, and the discard takes it back there too.</summary>
    [AvaloniaFact]
    public async Task DiscardTakesBackADraftThatTheSettingsCouldNotTake( )
    {
        using var profile = new SettingsProfile( );
        profile.WriteOutside( config => config with
        {
            RenderProfiles = config.RenderProfiles with { Profiles = [new RenderProfileConfig { Id = "ocean", Name = "Ocean" }] }
        } );

        var window = await profile.OpenAsync( RenderProfileNames.Section );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_0_id" ), "print" );
        await AboutWindowTests.Settle( );

        await PressAsync( window, EditorNames.Discard );

        Assert.Equal( "ocean", AboutWindowTests.Find<TextBox>( window, "profile_0_id" ).Text );
        Assert.Equal( "All changes saved", Text( window, EditorNames.SaveState ) );
    }

    [Fact]
    public async Task EachChangeCountsOnce( )
    {
        using var profile = new SettingsProfile( );
        var document = new ConfigurationDocument( new( profile.Paths ) );
        var styles = new StyleLibraryDocument( new( profile.Paths.Styles ) );
        await document.LoadAsync( );
        await styles.LoadAsync( );
        var session = new SettingsSession( document, styles );
        Assert.Equal( 0, UnsavedChanges.Count( session ) );

        document.Update( config => WithThickness( config, config.Drawing.DefaultThickness + 1 ) );
        Assert.Equal( 1, UnsavedChanges.Count( session ) );
        document.Update( WithPenKey );
        Assert.Equal( 2, UnsavedChanges.Count( session ) );

        // A palette renamed in place, one added before it, and a slot filled.
        styles.Update( library => library with { Palettes = library.Palettes.SetItem( 0, library.Palettes[0] with { Name = "Mine" } ) } );
        Assert.Equal( 3, UnsavedChanges.Count( session ) );
        styles.Update( library => library with { Palettes = library.Palettes.Insert( 0, library.Palettes[0] with { Name = "First" } ) } );
        Assert.Equal( 4, UnsavedChanges.Count( session ) );
        styles.Update( library => library with { Slots = PresetsTestHost.Seeded( ).Slots.SetItem( 1, null ) } );
        Assert.Equal( 5, UnsavedChanges.Count( session ) );
    }

    private static AppConfig WithPenKey( AppConfig config ) =>
        config with { Keybindings = config.Keybindings.SetItem( new CommandId( CommandIds.ToolPen ), ImmutableArray.Create( "Ctrl+Alt+9" ) ) };
}
