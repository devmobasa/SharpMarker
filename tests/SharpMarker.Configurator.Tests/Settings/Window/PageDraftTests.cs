using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using static SharpMarker.Configurator.Tests.SettingsProfile;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// A colour profile or a board template that cannot be used stays on its card and never reaches the settings. It is unsaved work all the
/// same: the save bar counts it, a save is refused for it, and closing asks.
/// </summary>
public sealed class PageDraftTests
{
    [AvaloniaFact]
    public async Task AnInvalidColourProfileIsUnsavedAndRefusesTheSave( )
    {
        using var profile = new SettingsProfile( );
        profile.WriteOutside( config => WithProfiles( config, "ocean" ) );
        var window = await profile.OpenAsync( RenderProfileNames.Section );
        var id = AboutWindowTests.Find<TextBox>( window, "profile_0_id" );

        SettingsWindowTests.Type( id, "print" );
        await AboutWindowTests.Settle( );

        Assert.False( profile.Document.Dirty );
        Assert.Equal( "Unsaved changes", Text( window, EditorNames.SaveState ) );
        await AssertRefusesAndAsks( window, AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text! );

        SettingsWindowTests.Type( id, "ocean" );
        await AboutWindowTests.Settle( );
        Assert.Equal( "All changes saved", Text( window, EditorNames.SaveState ) );
    }

    [AvaloniaFact]
    public async Task AnInvalidBoardTemplateIsUnsavedAndRefusesTheSave( )
    {
        using var profile = new SettingsProfile( );
        profile.WriteOutside( config => WithTemplates( config, "notes" ) );
        var window = await profile.OpenAsync( ConfiguratorSections.Boards );
        BoardGalleryTestActions.Select( window, "notes" );
        var id = AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 0, BoardsNames.Id ) );

        SettingsWindowTests.Type( id, "" );
        await AboutWindowTests.Settle( );

        Assert.False( profile.Document.Dirty );
        Assert.Equal( "Unsaved changes", Text( window, EditorNames.SaveState ) );
        await AssertRefusesAndAsks( window, ConfiguratorText.English.Boards.Problems[BoardTemplateProblem.InvalidId] );

        SettingsWindowTests.Type( id, "notes" );
        await AboutWindowTests.Settle( );
        Assert.Equal( "All changes saved", Text( window, EditorNames.SaveState ) );
    }

    /// <summary>An id stops being taken when the other profile gives it up; the draft that waited for it is then written and stops nothing.</summary>
    [AvaloniaFact]
    public async Task AProfileThatWaitedForItsIdIsWrittenOnceTheIdIsFree( )
    {
        using var profile = new SettingsProfile( );
        profile.WriteOutside( config => WithProfiles( config, "ocean", "forest" ) );
        var window = await profile.OpenAsync( RenderProfileNames.Section );

        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_1_id" ), "ocean" );
        Assert.Equal( ["ocean", "forest"], profile.Document.Config.RenderProfiles.Profiles.Select( item => item.Id ) );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "profile_0_id" ), "lake" );
        await AboutWindowTests.Settle( );

        Assert.Equal( ["lake", "ocean"], profile.Document.Config.RenderProfiles.Profiles.Select( item => item.Id ) );
        Assert.True( window.Saving.CanSave( SaveScope.Both ) );
    }

    [AvaloniaFact]
    public async Task ATemplateThatWaitedForItsIdIsWrittenOnceTheIdIsFree( )
    {
        using var profile = new SettingsProfile( );
        profile.WriteOutside( config => WithTemplates( config, "notes", "plans" ) );
        var window = await profile.OpenAsync( ConfiguratorSections.Boards );

        BoardGalleryTestActions.Select( window, "plans" );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 1, BoardsNames.Id ) ), "notes" );
        Assert.Equal( ["notes", "plans"], profile.Document.Config.Boards.Templates.Select( item => item.Id ) );
        BoardGalleryTestActions.Select( window, "notes" );
        SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 0, BoardsNames.Id ) ), "tasks" );
        await AboutWindowTests.Settle( );

        Assert.Equal( ["tasks", "notes"], profile.Document.Config.Boards.Templates.Select( item => item.Id ) );
        Assert.True( window.Saving.CanSave( SaveScope.Both ) );
    }

    private static async Task AssertRefusesAndAsks( EditorWindow window, string problem )
    {
        Assert.False( await window.Saving.SaveAsync( new( ) ) );
        Assert.Contains( problem, window.Saving.Bar.Detail, StringComparison.Ordinal );
        Assert.False( AboutWindowTests.Find<Button>( window, EditorNames.Save ).IsEnabled );

        window.Close( );
        await AboutWindowTests.Settle( );

        Assert.True( window.IsVisible );
        Assert.True( Shows( window, EditorNames.DiscardAndClose ) );
        window.Saving.ContinueEditing( );
    }

    private static AppConfig WithProfiles( AppConfig config, params string[] ids ) => config with
    {
        RenderProfiles = config.RenderProfiles with { Profiles = [.. ids.Select( id => new RenderProfileConfig { Id = id, Name = id } )] }
    };

    private static AppConfig WithTemplates( AppConfig config, params string[] ids ) => config with
    {
        Boards = config.Boards with { Templates = [.. ids.Select( id => new BoardTemplateConfig { Id = id, Name = id } )] }
    };
}
