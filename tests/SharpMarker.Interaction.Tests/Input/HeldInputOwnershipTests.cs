using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HeldInputOwnershipTests
{

    [Fact]
    public void PopupAcceptsEscapeAfterMouseClickAndFocusLossReleasesAllButtons( )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( "overflow", new( 100, 80, 140, 100 ) );
        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:back" );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        s
            .Press( 250, 250, button: MouseButton.Middle )
            .Send( new FocusChanged( 0, true, true, false ) );

        s
            .Press( 250, 250 )
            .Move( 300, 260 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void HeldKeyStopsOnKeyboardLeaveAndBuildDoesNotChangeSessionOrDraft( )
    {
        var s = Scenario
            .Start( )
            .Key( "Plus" );

        var width = s.Session.Tools.StyleFor( Tool.Pen ).Width;

        s
            .Send( new FocusChanged( 0, true, false, false ) )
            .Key( "Plus", repeat: true );

        Assert.Equal( width, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" );

        var before = s.Session;
        var draft = Assert.Single( s.App.State.Preview!.Shapes );
        s.App.Build( );
        s.App.Build( );
        Assert.Same( before, s.Session );
        Assert.Same( draft, Assert.Single( s.App.State.Preview!.Shapes ) );
    }

    [Fact]
    public void HeldNudgeIsOneUndoStepAndCannotResumeAfterPanelCloses( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 200, 210 )
            .Release( );

        var start = Assert.Single( s.Scene.Shapes ).Placement.Origin;

        var undo = s.UndoCount;
        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Right, repeat: true )
            .Key( TestKeys.Right, repeat: true );

        Assert.Equal( start.X + 3, Assert.Single( s.Scene.Shapes )
            .Placement.Origin.X );

        Assert.Equal( undo + 1, s.UndoCount );
        s
            .Command( CommandNames.ToggleSceneList )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Right, repeat: true );

        Assert.Equal( start.X + 3, Assert.Single( s.Scene.Shapes )
            .Placement.Origin.X );

        s
            .Key( TestKeys.Right, pressed: false )
            .Key( TestKeys.Right );

        Assert.Equal( undo + 2, s.UndoCount );
    }

    public static IEnumerable<object[]> RepeatCommands => CommandDefinitionsForTests( )
        .Where( command => command.Specification.Repeatable )
        .Select( command => new object[] { command.Name, command.Specification.DefaultBindings.FirstOrDefault( ) ?? "Ctrl+Alt+9" } );

    private static IEnumerable<CommandDef> CommandDefinitionsForTests( ) => new CommandCatalog( new( ), UiText.English.Commands, UiText.English.Drag ).All;

    [Theory]
    [MemberData( nameof( RepeatCommands ) )]
    public void EveryRepeatCommandRunsWhileOwnedAndStopsWhenAWidgetTakesFocus( string name, string binding )
    {
        var definition = new CommandCatalog( new( ), UiText.English.Commands, UiText.English.Drag ).Get( name );
        var config = new AppConfig( );
        if ( definition.Specification.DefaultBindings.IsEmpty )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( definition.Id, [binding] ) };
        }

        var s = Scenario
            .Start( config )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Press( 400, 300 )
            .Move( 440, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Key( TestKeys.Tab );

        if ( name == CommandNames.ZoomOut )
        {
            s
                .Command( CommandNames.ZoomIn )
                .Command( CommandNames.ZoomIn )
                .Command( CommandNames.ZoomIn );
        }

        if ( name == CommandNames.DecreaseSpotlightMagnification )
        {
            s.Command( CommandNames.IncreaseSpotlightMagnification ).Command( CommandNames.IncreaseSpotlightMagnification );
        }

        s.Key( binding );
        var once = Fingerprint( s );
        s.Key( binding, repeat: true );
        Assert.NotEqual( once, Fingerprint( s ) );
        s.Command( CommandNames.FocusToolbar );
        var focused = Fingerprint( s );
        s.Key( binding, repeat: true );
        Assert.Equal( focused, Fingerprint( s ) );
    }

    private static string Fingerprint( Scenario s )
    {
        var tools = s.Session.Tools;
        var pen = tools.StyleFor( Tool.Pen );
        var highlighter = tools.StyleFor( Tool.Highlighter );
        var positions = string.Join( ";", s.Scene.Shapes.Select( shape => shape.Placement.Origin ) );

        return string.Join( "|", s.App.State.SpotlightMagnification, s.App.State.Primary, s.App.State.Viewport,
            tools.Text.Size, pen.Width, highlighter.Opacity, positions );
    }
}
