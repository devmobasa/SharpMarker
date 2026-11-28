using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ConfiguratorDeepLinkTests
{
    [AvaloniaTheory]
    [InlineData( "boards.switch-recent" )]
    [InlineData( "app.open-capture-folder" )]
    [InlineData( "app.open-configurator-keybindings" )]
    [InlineData( "app.open-configurator-boards" )]
    [InlineData( "app.open-configurator-presets" )]
    [InlineData( "app.open-configurator-onboarding-hints" )]
    [InlineData( "app.interface-language" )]
    [InlineData( "tool.reset-defaults" )]
    public async Task TheNewCommandsCanBeReboundFromTheKeybindingsPage( string id )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var suffix = id
                .Replace( '.', '_' )
                .Replace( '-', '_' );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.OfSuffix( KeybindingNames.EditText, suffix ) ) );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, KeybindingNames.OfSuffix( KeybindingNames.TextEditor, suffix ) ), "Ctrl+Alt+J" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.OfSuffix( KeybindingNames.TextApply, suffix ) ) );

            Assert.Equal( ["Ctrl+Alt+J"], document.Config.Keybindings[new CommandId( id )] );
            Assert.True( await document.SaveAsync( ) );
        }, "keybindings" );
    }

    [Theory]
    [InlineData( ConfiguratorSections.Keybindings )]
    [InlineData( ConfiguratorSections.Boards )]
    [InlineData( ConfiguratorSections.Presets )]
    [InlineData( ConfiguratorSections.Overlay )]
    [InlineData( "capture" )]
    [InlineData( "background" )]
    public void SectionIsAcceptedInEveryEditorLaunchForm( string section )
    {
        Assert.Equal( new CompanionLaunch.Editor( null, false, section ), CompanionLaunch.Parse( ["--section", section], null ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", false, section ),
            CompanionLaunch.Parse( ["--config", "a.json", "--section", section], null ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", true, section ),
            CompanionLaunch.Parse( ["--owner-pipe", "--config", "a.json", "--section", section], null ) );
    }

    [Theory]
    [InlineData( "--section" )]
    [InlineData( "--section", "" )]
    [InlineData( "--section", "Keybindings" )]
    [InlineData( "--section", "schemaVersion" )]
    [InlineData( "--section", "quick_colors" )]
    [InlineData( "--section", "boards", "--section", "overlay" )]
    [InlineData( "--about", "--section", "boards" )]
    [InlineData( "--pick-png", "--section", "boards" )]
    [InlineData( "--owner-pipe", "--section", "boards" )]
    [InlineData( "--config", "a.json", "--section", "missing" )]
    public void InvalidOrMixedSectionArgumentsAreUsageErrors( params string[] arguments )
    {
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, null ) );
    }

    [Fact]
    public void SearchIsAcceptedInEveryEditorLaunchFormAndCombinesWithSection( )
    {
        Assert.Equal( new CompanionLaunch.Editor( null, false, null, "pen width" ), CompanionLaunch.Parse( ["--search", "pen width"], null ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", false, null, "x" ), CompanionLaunch.Parse( ["--config", "a.json", "--search", "x"], null ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", true, null, "x" ),
            CompanionLaunch.Parse( ["--owner-pipe", "--config", "a.json", "--search", "x"], null ) );

        Assert.Equal( new CompanionLaunch.Editor( null, false, "boards", "x" ), CompanionLaunch.Parse( ["--section", "boards", "--search", "x"], null ) );
        Assert.Equal( new CompanionLaunch.Editor( null, false, "boards", "x" ), CompanionLaunch.Parse( ["--search", "x", "--section", "boards"], null ) );
        Assert.Equal( new CompanionLaunch.Editor( "a.json", true, "boards", "x y" ),
            CompanionLaunch.Parse( ["--owner-pipe", "--config", "a.json", "--section", "boards", "--search", "x y"], null ) );
    }

    [Theory]
    [InlineData( "--search" )]
    [InlineData( "--search", "" )]
    [InlineData( "--search", "  " )]
    [InlineData( "--search", "a", "--search", "b" )]
    [InlineData( "--search", "a", "--section", "missing" )]
    [InlineData( "--about", "--search", "x" )]
    [InlineData( "--pick-png", "--search", "x" )]
    [InlineData( "--version", "--search", "x" )]
    [InlineData( "--owner-pipe", "--search", "x" )]
    [InlineData( "--config", "--search", "x" )]
    public void InvalidOrMixedSearchArgumentsAreUsageErrors( params string[] arguments )
    {
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, null ) );
    }

    [AvaloniaTheory]
    [InlineData( ConfiguratorSections.Keybindings, "Keybindings" )]
    [InlineData( ConfiguratorSections.Boards, "Boards" )]
    [InlineData( ConfiguratorSections.Overlay, "Overlay" )]
    public async Task TheLaunchSectionIsVisibleAndSurvivesRebuild( string section, string caption )
    {
        var launch = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse( ["--section", section], null ) );

        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var sections = AboutWindowTests.Find<ListBox>( window, EditorNames.SettingsSections );
            var selected = Assert.IsType<ListBoxItem>( sections.SelectedItem );
            var sidebarCaption = section == ConfiguratorSections.Overlay ? "General" : caption;
            Assert.Equal( sidebarCaption, selected.Content );
            Assert.Equal( caption, SettingsSearchWindowTests.PageTitle( window ) );
            Assert.NotNull( AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage ).Content );
            Dispatcher.UIThread.RunJobs( );
            window.UpdateLayout( );
            Assert.Equal( EditorNames.SettingsSearch, (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );

            window.Rebuild( );

            Assert.Equal( section, Assert.IsType<ListBoxItem>( sections.SelectedItem ).Tag );
            await Task.CompletedTask;
        }, launch.Section );
    }
}
