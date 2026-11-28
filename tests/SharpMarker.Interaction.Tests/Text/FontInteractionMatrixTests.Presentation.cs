using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontInteractionMatrixTests
{
    private static readonly (string Name, string Id, string Key)[] PresentationCommands =
    [
        ("toggle_quick_help", "present.toggle-quick-help", "Shift+F1"),
        ("toggle_floating_badge", "present.toggle-floating-badge", "Ctrl+Alt+B"),
        ("toggle_zoom_chip", "present.toggle-zoom-chip", "Ctrl+Alt+Z"),
        ("duplicate_board", "boards.duplicate-board", "Ctrl+Alt+D"),
        ("peek_boards", "scenes.peek-boards", "F3")
    ];

    public static IEnumerable<object[]> PresentationMatrix( )
    {
        var panels = new[]
        {
            "radial", "pen-feel", "properties", "menu", "toolbar-popup", "palette", "help", "font-picker", "boards", "sessions", "board-editor",
            "slider-entry", "typed-slider-entry", "color-picker", "prompt", "crop", "polygon-draft", "text-new", "text-existing", "text-composition",
            "sticky-text", "idle"
        };

        var states = Interactions
            .Where( pair => pair.Value.Captured || pair.Value.Edit is not null || panels.Contains( pair.Key ) )
            .Select( pair => pair.Key )
            .Append( "pen-feel-press" );

        return states.SelectMany( state => PresentationCommands.SelectMany( command => (Interactions.GetValueOrDefault( state )
                                                                                            ?.OwnsKeys ==
                                                                                        true
            ? new[] { "command", "key", "arrow" }
            : ["command", "key", "arrow", "enter"]).SelectMany( route =>
            (route == "command" ? new[] { 0 } : [0, 1, 3]).Select( repeats => new object[] { state, command.Name, route, repeats } ) ) ) );
    }

    public static IEnumerable<object[]> HeldFontShortcuts( ) =>
        new[] { "open_font_picker", "cycle_font_family", "cycle_font_family_previous" }.SelectMany( command =>
            new[] { "radial-size", "toolbar-slider", "crop-drag" }.Select( state => new object[] { command, state } ) );

    [Theory]
    [MemberData( nameof( HeldFontShortcuts ) )]
    public void RefusedFontShortcutsKeepTheirOwnershipOnRepeat( string command, string state )
    {
        var s = Prepare( state, Route.Set, beforeState: scenario => scenario.App.ApplyConfiguration( scenario.App.State.Config with
        {
            Keybindings = scenario.App.State.Config.Keybindings.SetItem( scenario.App.Commands.Get( command )
                .Id, ["Ctrl+Alt+Enter"] )
        } ) );

        var session = s.Session;
        var preview = s.App.State.Preview;
        var tools = s.App.State.PreviewTools;
        var capture = s.App.Router.Captured;
        var surfaces = s.App.State.Surfaces.Items.ToArray( );
        Assert.NotNull( capture );
        for ( var index = 0; index < 4; index++ )
        {
            s.Key( "Ctrl+Alt+Enter", repeat: index > 0 );
            Assert.Same( session, s.Session );
            AssertPreviewUnchanged( s, preview );
            Assert.Same( tools, s.App.State.PreviewTools );
            Assert.Equal( capture, s.App.Router.Captured );
            Assert.Equal( surfaces, s.App.State.Surfaces.Items );
        }

        s.Key( "Ctrl+Alt+Enter", pressed: false );
        ContinuePresentationInteraction( s, state, null, command );
    }

    [Theory]
    [MemberData( nameof( PresentationMatrix ) )]
    public void PresentationCommandsPreserveEveryActiveInteraction( string state, string name, string route, int repeats )
    {
        var source = state == "pen-feel-press" ? "pen-feel" : state;
        var active = Interactions[source];
        StyleEditSession? edit = null;
        var key = route != "command";
        var chord = route switch
        {
            "arrow" => "Ctrl+Alt+ArrowLeft",
            "enter" => "Ctrl+Alt+Enter",
            _ => PresentationCommands.Single( command => command.Name == name )
                .Key
        };

        var s = Prepare( source, Route.Set, beforeState: scenario => BindPresentationCommands( scenario, name, chord ), previewed: value => edit = value,
            whiteboard: true );

        if ( state == "pen-feel-press" )
        {
            var feel = Assert.IsType<PenFeelVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "pen-feel" )
                .Payload );

            var bar = PenFeelLayout.Bar( feel.Panel, 0, 4, feel.Meters[0].Bars ).Center;

            s.Press( bar.X, bar.Y );
        }

        s.App.Build( );
        var session = s.Session;
        var preview = s.App.State.Preview;
        var tools = s.App.State.PreviewTools;
        var capture = s.App.Router.Captured;
        var surfaces = s.App.State.Surfaces.Items.ToArray( );
        var text = s.App.Router.TextInput;
        var draft = s.App.Widgets.TypedShape;
        var selection = s.App.State.Selection;
        var composition = s
            .App.Build( )
            .Any( node => node.Payload is TextSelectionVisual { Underline: true } );

        var visible = Shown( s, name );
        var badge = name is CommandNames.ToggleFloatingBadge or CommandNames.ToggleZoomChip;
        var keyOwned = key && (active.OwnsKeys || state == "help" && name != CommandNames.ToggleQuickHelp);
        var blocked = PresentationBlocked( active, state, badge );
        var badgeAllowed = badge && !state.StartsWith( "review", StringComparison.Ordinal );
        for ( var index = 0; index <= repeats; index++ )
        {
            if ( key )
            {
                s.Key( chord, repeat: index > 0 );
            }
            else
            {
                s.Command( name );
            }

            AssertResult( );
        }

        if ( badge || blocked || keyOwned )
        {
            if ( key )
            {
                s.Key( chord, pressed: false );
                AssertResult( );
            }

            ContinuePresentationInteraction( s, state, edit, name );
        }

        void AssertResult( )
        {
            if ( name == CommandNames.PeekBoards && state == "boards" && key )
            {
                Assert.Same( session, s.Session );
                Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
                Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );

                return;
            }

            if ( badge || blocked || keyOwned )
            {
                Assert.Same( session, s.Session );
                AssertPreviewUnchanged( s, preview );
                Assert.Same( tools, s.App.State.PreviewTools );
                Assert.Equal( capture, s.App.Router.Captured );
                Assert.Equal( surfaces, s.App.State.Surfaces.Items );
                Assert.Equal( text?.Text, s.App.Router.TextInput?.Text );
                Assert.Equal( draft, s.App.Widgets.TypedShape );
                Assert.Equal( selection, s.App.State.Selection );
                Assert.Equal( composition, s
                    .App.Build( )
                    .Any( node => node.Payload is TextSelectionVisual { Underline: true } ) );

                Assert.True( edit?.IsActive ?? true );
                Assert.Equal( badgeAllowed && !keyOwned ? !visible : visible, Shown( s, name ) );

                return;
            }

            AssertOpenedPresentation( s, name, session, draft );
        }
    }

    private static bool PresentationBlocked( ActiveCase active, string state, bool badge ) =>
        active.Refuse || state is "board-editor" or "pen-feel-press" || state == "text-composition" && !badge;

    /// <summary>What a toggle under test shows: the zoom pill for its own command, the floating badge for every other.</summary>
    private static bool Shown( Scenario s, string name ) =>
        name == CommandNames.ToggleZoomChip ? s.App.State.ZoomPillVisible : s.App.State.FloatingBadgeVisible;

    private static void AssertOpenedPresentation( Scenario s, string name, Session session, Shape? draft )
    {
        if ( name == CommandNames.ToggleQuickHelp )
        {
            Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
            Assert.Same( session, s.Session );
            Assert.Equal( draft, s.App.Widgets.TypedShape );

            return;
        }

        if ( name == CommandNames.PeekBoards )
        {
            Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        }
        else
        {
            Assert.Equal( session.Document.Boards.Length + 1, s.Session.Document.Boards.Length );
            Assert.EndsWith( " (copy)", s.Session.Document.ActiveBoard.Name, StringComparison.Ordinal );
        }

        if ( draft is TextShape typed )
        {
            Assert.Contains( s.Scene.Shapes.OfType<TextShape>( ), shape => shape.Text == typed.Text );
        }
    }

    private static void BindPresentationCommands( Scenario s, string name, string chord )
    {
        var config = s.App.State.Config;
        foreach ( var command in PresentationCommands )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( command.Id ), [command.Name == name ? chord : command.Key] ) };
        }

        s.App.ApplyConfiguration( config );
    }

    private static void AssertPreviewUnchanged( Scenario s, Scene? before )
    {
        var after = s.App.State.Preview;
        if ( before is null )
        {
            Assert.Null( after );

            return;
        }

        Assert.NotNull( after );
        Assert.True( SceneEquality.Equivalent( before, after, s.App.State.Kinds ) );
    }

    private static void ContinuePresentationInteraction( Scenario s, string state, StyleEditSession? edit, string name )
    {
        if ( state == "text-composition" )
        {
            s
                .Send( new TextPreedit( 0, "", 0, 0 ) )
                .Text( " composed" )
                .Key( TestKeys.Enter );

            Assert.Contains( s.Scene.Shapes.OfType<TextShape>( ), shape => shape.Text.EndsWith( " composed", StringComparison.Ordinal ) );
            Assert.True( s.App.Availability( name )
                .Available );
        }
        else if ( state == "color-picker" )
        {
            s.Text( "ABCDEF" );
            Assert.Equal( "ABCDEF", s.App.Router.TextInput?.Text );
            s.Key( TestKeys.Escape );
        }
        else if ( state is "toolbar-slider" or "properties-slider" )
        {
            var undo = s.UndoCount;
            var before = s
                .Scene.Shapes.OfType<TextShape>( )
                .Single( ).TextStyle.Size;

            var owner = state == "toolbar-slider" ? "toolbar:font" : "properties:fontSize";
            var node = s
                .App.Build( )
                .Single( node => node.Key.Owner == owner );

            var slider = Assert.IsType<WidgetVisual>( node.Payload ).Slider!;

            var track = Slider.Track( node.Bounds, slider.Inline );
            s
                .Move( track.Left + track.Width * .9f, track.Top )
                .Release( );

            Assert.Equal( undo + 1, s.UndoCount );
            Assert.NotEqual( before, s
                .Scene.Shapes.OfType<TextShape>( )
                .Single( )
                .TextStyle.Size );
        }
        else if ( state == "radial-size" )
        {
            var undo = s.UndoCount;
            s
                .Move( 780, 400 )
                .Release( );

            Assert.Equal( undo + 1, s.UndoCount );
            Assert.True( s
                             .App.Build( )
                             .Select( node => node.Payload )
                             .OfType<RadialMenuVisual>( )
                             .Single( )
                             .Size!.Fraction >
                         .8f );
        }
        else if ( state is "crop" or "crop-drag" )
        {
            var undo = s.UndoCount;
            var before = s
                .Scene.Shapes.OfType<ImageShape>( )
                .Single( );

            if ( state == "crop" )
            {
                DragHandle( s, "image-crop:nw" );
            }

            ReleaseButtons( s );
            s.Key( TestKeys.Enter );
            Assert.DoesNotContain( "image-crop", s.Surfaces );
            Assert.Equal( undo + 1, s.UndoCount );
            Assert.NotEqual( before, s
                .Scene.Shapes.OfType<ImageShape>( )
                .Single( ) );
        }
        else
        {
            ReleaseButtons( s );
            edit?.Commit( );
        }
    }
}
