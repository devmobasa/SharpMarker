using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>What a screen reader calls the controls: a name of their own, the value they hold and the choice in effect.</summary>
public sealed class ControlNameTests
{
    private const string EditSuffix = "edit";

    public static IEnumerable<object[]> AllSections => SettingsSections.Order.Select( section => new object[] { section } );

    /// <summary>Two controls with the same name, or one without any, leave a screen reader user guessing which one has the focus.</summary>
    [AvaloniaTheory]
    [MemberData( nameof( AllSections ) )]
    public async Task EveryEnabledControlHasItsOwnName( string page )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Fill( window, document );
            EditorTests.SelectSection( window, page );
            OpenProfileEditors( window );
            window.UpdateLayout( );

            AssertOwnNames( window );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EveryRowOfTheChangedViewHasItsOwnNames( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Fill( window, document );
            document.Update( config => config with
            {
                ClickHighlight = config.ClickHighlight with { Enabled = !config.ClickHighlight.Enabled },
                InputHud = config.InputHud with { Enabled = !config.InputHud.Enabled },
                Drawing = config.Drawing with { DefaultThickness = 12 }
            } );
            window.Rebuild( );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );
            window.UpdateLayout( );

            AssertOwnNames( window );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ARenamedProfileRenamesItsButtons( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Fill( window, document );
            EditorTests.SelectSection( window, RenderProfileNames.Section );
            var edit = AboutWindowTests.Find<Button>( window, RenderProfileFields.Prefix + "0_" + EditSuffix );
            AboutWindowTests.Click( edit );
            Assert.Equal( "Edit, Ocean", AutomationProperties.GetName( edit ) );

            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, RenderProfileFields.Prefix + "0_" + RenderProfileFields.Name ), "Reef" );

            Assert.Equal( "Edit, Reef", AutomationProperties.GetName( edit ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheSelectedBoardAndTheThemeInUseSaySo( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Fill( window, document );
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            var kanban = AboutWindowTests.Find<Button>( window, BoardsNames.GalleryPart( "kanban", BoardsNames.Select ) );
            AboutWindowTests.Click( kanban );
            Assert.Equal( "Kanban, chosen", AutomationProperties.GetName( kanban ) );

            var sprint = AboutWindowTests.Find<Button>( window, BoardsNames.GalleryPart( "sprint", BoardsNames.Select ) );
            AboutWindowTests.Click( sprint );
            Assert.Equal( "Kanban", AutomationProperties.GetName( kanban ) );
            Assert.Equal( "Sprint, chosen", AutomationProperties.GetName( sprint ) );

            EditorTests.SelectSection( window, "ui" );
            var light = AboutWindowTests.Find<Button>( window, "ui_theme_card_Light" );
            Assert.Equal( "Light", AutomationProperties.GetName( light ) );

            AboutWindowTests.Click( light );
            Assert.Equal( "Light · in use", AutomationProperties.GetName( light ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Checks the page and the window around it apart: a page's Save switch and the save bar's Save are told apart by where they are.</summary>
    internal static void AssertOwnNames( Window window )
    {
        var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
        var controls = FocusPass
            .Interactive( window )
            .ToLookup( control => control.GetVisualAncestors( ).Contains( page ) );
        var problems = Problems( controls[true] )
            .Concat( Problems( controls[false] ) )
            .ToArray( );

        Assert.True( problems.Length == 0, string.Join( Environment.NewLine, problems ) );
    }

    private static IEnumerable<string> Problems( IEnumerable<Control> controls ) => controls
        .GroupBy( control => ControlAutomationPeer.CreatePeerForElement( control ).GetName( ).Trim( ), StringComparer.CurrentCultureIgnoreCase )
        .Where( group => !IsName( group.Key ) || (group.Count( ) > 1 && !IsNumberWithSlider( group )) )
        .Select( group => $"\"{group.Key}\" - {string.Join( ", ", group.Select( FocusPass.Describe ) )}" );

    /// <summary>A button whose content is a panel without a name is called by the panel's type.</summary>
    private static bool IsName( string name ) => name.Length > 0 && !name.StartsWith( "Avalonia.", StringComparison.Ordinal );

    /// <summary>A number box and the slider beside it change one setting, and their roles tell them apart.</summary>
    private static bool IsNumberWithSlider( IEnumerable<Control> controls ) =>
        controls.ToArray( ) is [NumericUpDown, Slider] or [Slider, NumericUpDown];

    private static void Fill( EditorWindow window, ConfigurationDocument document )
    {
        document.Update( config => config with
        {
            Boards = config.Boards with { Templates = Templates },
            RenderProfiles = config.RenderProfiles with { Profiles = Profiles }
        } );
        window.Rebuild( );
    }

    private static void OpenProfileEditors( Window window )
    {
        var buttons = FocusPass
            .Interactive( window )
            .OfType<Button>( )
            .Where( IsProfileEdit )
            .ToArray( );

        foreach ( var button in buttons )
        {
            AboutWindowTests.Click( button );
        }
    }

    private static bool IsProfileEdit( Button button ) =>
        button.Name is { } name && name.StartsWith( RenderProfileFields.Prefix, StringComparison.Ordinal ) &&
        name.EndsWith( "_" + EditSuffix, StringComparison.Ordinal );

    private static readonly ImmutableArray<BoardTemplateConfig> Templates =
    [
        new( ) { Id = "sprint", Name = "Sprint" },
        new( ) { Id = "kanban", Name = "Kanban" }
    ];

    private static readonly ImmutableArray<RenderProfileConfig> Profiles =
    [
        new( ) { Id = "ocean", Name = "Ocean", Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }, new( ) { From = "#00FF00", To = "#0000FF" }] },
        new( ) { Id = "lagoon", Name = "Lagoon", Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }] }
    ];
}
