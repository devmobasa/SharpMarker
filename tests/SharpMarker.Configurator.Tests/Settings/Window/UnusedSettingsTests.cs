using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.SettingsProfile;

namespace SharpMarker.Configurator.Tests;

/// <summary>Settings says what it could not use in the settings file for as long as the file holds it, and leads to the setting.</summary>
public sealed class UnusedSettingsTests
{
    private const string BadProfile = """{"id":"sunset","name":"Sunset","mappings":[{"from":"#ff00","to":"#00ff00"}]}""";

    private const string BadValues = """{"drawing":{"defaultThickness":"thick","unknown":1},"overlay":{"showStatusBar":"yes"}}""";

    [AvaloniaFact]
    public async Task TheNoticeOutlivesAnEditAndLeadsToTheSetting( )
    {
        using var profile = new SettingsProfile( );
        File.WriteAllText( profile.Paths.Config, BadValues );
        var window = await profile.OpenAsync( ConfiguratorSections.Boards );
        AssertNotice( window );
        Assert.Contains( "Loaded with issues · drawing.unknown: unknown setting", Text( window, EditorNames.SaveDetail ), StringComparison.Ordinal );
        Assert.DoesNotContain( "drawing.defaultThickness", Text( window, EditorNames.SaveDetail ), StringComparison.Ordinal );

        profile.Document.Update( config => config with { Drawing = config.Drawing with { FontSize = 31 } } );
        window.Saving.Bar.Refresh( );
        AssertNotice( window );
        Assert.True( window.Saving.CanSave( SaveScope.Both ) );

        AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, NameParts.Numbered( EditorNames.ShowProblemPrefix, 0 ) ) );
        await AboutWindowTests.Settle( );
        var focused = Assert.IsAssignableFrom<Control>( window.FocusManager!.GetFocusedElement( ) );
        Assert.Contains( focused.GetSelfAndVisualAncestors( ).OfType<Control>( ), control => control.Name == "drawing_defaultThickness" );

        await PressAsync( window, EditorNames.Save );
        Assert.False( Shows( window, EditorNames.SaveProblems ) );
        Assert.DoesNotContain( "could not be used", Text( window, EditorNames.SaveDetail ) ?? "", StringComparison.Ordinal );
    }

    [AvaloniaFact]
    public async Task AnEntryStaysInTheFileAndInTheNoticeAfterASave( )
    {
        using var profile = new SettingsProfile( );
        File.WriteAllText( profile.Paths.Config, "{\"renderProfiles\":{\"profiles\":[{\"id\":\"ocean\",\"name\":\"Ocean\"}," + BadProfile + "]}}" );
        var window = await profile.OpenAsync( ConfiguratorSections.Boards );
        const string note = "1 entry could not be used. It stays in config.json as written until you correct or remove it there.";
        Assert.Equal( note, Text( window, EditorNames.SaveDetail ) );
        Assert.Equal( ["Colour profiles · entry 2: value not allowed"], Rows( window ) );

        profile.EditThickness( profile.SavedThickness + 1 );
        window.Saving.Bar.Refresh( );
        await PressAsync( window, EditorNames.Save );

        Assert.Contains( BadProfile, File.ReadAllText( profile.Paths.Config ), StringComparison.Ordinal );
        Assert.Equal( note, Text( window, EditorNames.SaveDetail ) );
        Assert.Equal( ["Colour profiles · entry 2: value not allowed"], Rows( window ) );

        // The user corrects the entry in the file, which Settings reads again.
        File.WriteAllText( profile.Paths.Config, File.ReadAllText( profile.Paths.Config ).Replace( "#ff00\"", "#ff0000\"", StringComparison.Ordinal ) );
        await PressAsync( window, EditorNames.Reload );

        Assert.False( Shows( window, EditorNames.SaveProblems ) );
        Assert.Equal( ["ocean", "sunset"], profile.Document.Config.RenderProfiles.Profiles.Select( entry => entry.Id ) );
    }

    private static void AssertNotice( EditorWindow window )
    {
        Assert.Contains( "2 values could not be used. Saving resets them.", Text( window, EditorNames.SaveDetail ), StringComparison.Ordinal );
        Assert.Equal( ["Default thickness: value not allowed", "Show status bar: value not allowed"], Rows( window ) );
    }

    private static string[] Rows( EditorWindow window ) =>
    [
        .. AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SaveProblems )
            .GetVisualDescendants( )
            .OfType<Grid>( )
            .Where( row => row.Children is [TextBlock, Button] )
            .Select( row => (( TextBlock ) row.Children[0]).Text ?? "" )
    ];
}
