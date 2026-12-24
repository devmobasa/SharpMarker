using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class QuickHelpTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RefusedHeldToggleNeverBecomesHelpNavigation( bool quick )
    {
        var config = new AppConfig( );
        var s = Scenario
            .Start( config with { Keybindings = config.Keybindings.SetItem( new( "present.toggle-quick-help" ), ["Ctrl+Alt+PageDown"] ) },
                size: new( 800, 600 ) )
            .Command( quick ? "toggle_quick_help" : "toggle_help" );

        var title = s
            .App.Build( )
            .Single( node => node.Key.Owner == "help:title" ).Bounds.Center;

        s
            .Press( title.X - 200, title.Y )
            .Key( "Ctrl+Alt+PageDown" );

        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        var capture = s.App.Router.Captured;
        Assert.NotNull( capture );
        var rows = PaintedRows( );
        Assert.NotEmpty( rows );
        for ( var repeat = 0; repeat < 3; repeat++ )
        {
            s.Key( "Ctrl+Alt+PageDown", repeat: true );
            Assert.Equal( rows, PaintedRows( ) );
            Assert.Equal( capture, s.App.Router.Captured );
        }

        s
            .Key( "Ctrl+Alt+PageDown", pressed: false )
            .Release( )
            .Key( "Ctrl+Alt+PageDown" );

        Assert.Equal( !quick, s.Surfaces.Contains( TestSurfaceNames.Help ) );
        if ( !quick )
        {
            Assert.Contains( Rows( s ), row => row.Label == "Quick help" );
        }

        (NodeKey Key, Rect2 Bounds, string Label, bool Focused)[] PaintedRows( ) =>
        [
            .. s
                .App.Build( )
                .Where( node => node.Key.Owner == TestNodeNames.HelpRow )
                .Select( node =>
                {
                    var visual = Assert.IsType<WidgetVisual>( node.Payload );

                    return (node.Key, node.Bounds, visual.Label, visual.Focused);
                } )
        ];
    }

    [Theory]
    [InlineData( "present.toggle-quick-help", "Ctrl+Alt+ArrowDown" )]
    [InlineData( "present.toggle-quick-help", "Ctrl+Alt+ArrowUp" )]
    [InlineData( "present.toggle-quick-help", "Ctrl+Alt+PageDown" )]
    [InlineData( "present.toggle-quick-help", "Ctrl+Alt+PageUp" )]
    [InlineData( "present.toggle-help", "Ctrl+Alt+ArrowDown" )]
    [InlineData( "present.toggle-help", "Ctrl+Alt+ArrowUp" )]
    [InlineData( "present.toggle-help", "Ctrl+Alt+PageDown" )]
    [InlineData( "present.toggle-help", "Ctrl+Alt+PageUp" )]
    [InlineData( "present.toggle-help", TestKeys.CtrlU )]
    [InlineData( "present.toggle-help", "Ctrl+Alt+Backspace" )]
    public void HelpTogglesTakePrecedenceOverNavigationIncludingAfterReload( string id, string chord )
    {
        var config = new AppConfig( );
        var bound = config with { Keybindings = config.Keybindings.SetItem( new( id ), [chord] ) };
        var s = Scenario
            .Start( bound )
            .Key( chord );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        s.Key( chord );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        s.App.ApplyConfiguration( config );
        s.Command( id == "present.toggle-help" ? "toggle_help" : "toggle_quick_help" );
        s.App.ApplyConfiguration( bound );
        s.Key( chord );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    [Fact]
    public void QuickHelpTogglesDismissesAndSwitchesToFullHelp( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .PressDefaultKey( CommandNames.ToggleQuickHelp, "Shift+F1" );

        Assert.Contains( Rows( s ), row => row.Label == "Quick help" );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Shape Pen tool" );
        Assert.Contains( Rows( s ), row => row is { Label: "Line tool", Shortcut: "Shift + drag" } );
        s.Key( TestKeys.ShiftF1 );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        s
            .Key( TestKeys.ShiftF1 )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        s
            .Key( TestKeys.ShiftF1 )
            .Key( TestKeys.F1 );

        Assert.Contains( Rows( s ), row => row.Label == "Keyboard help" );
        s.Key( TestKeys.ShiftF1 );
        Assert.Contains( Rows( s ), row => row.Label == "Quick help" );
    }

    [Fact]
    public void ReboundAndUnboundKeysUpdateWhileTheCardIsOpen( )
    {
        var s = Scenario
            .Start( size: new( 1280, 1200 ) )
            .Command( CommandNames.ToggleQuickHelp );

        var config = new AppConfig( );
        s.App.ApplyConfiguration( config with
        {
            Keybindings = config
                .Keybindings.SetItem( new( CommandIds.ToolPen ), ["Ctrl+Alt+J"] )
                .SetItem( new( "edit.undo" ), [] )
                .SetItem( new( "tool.line" ), ["Shift+F2"] )
                .SetItem( new( "present.toggle-help" ), ["Shift+F3"] )
                .SetItem( new( "present.toggle-quick-help" ), ["Ctrl+Alt+H"] )
        } );

        Assert.Contains( Rows( s ), row => row is { Label: "Pen tool", Shortcut: "Ctrl+Alt+J / Left + drag" } );
        Assert.Contains( Rows( s ), row => row is { Label: "Undo", Shortcut: "Not bound" } );
        Assert.Contains( Rows( s ), row => row is { Label: "Line tool", Shortcut: "Shift+F2 / Shift + drag" } );
        Assert.Contains( Rows( s ), row => row is { Label: "Help", Shortcut: "Shift+F3" } );
        Assert.Contains( Rows( s ), row => row.Kind == WidgetKind.Hint && row.Label.Contains( "Ctrl+Alt+H", StringComparison.Ordinal ) );
        s.Key( "Ctrl+Alt+H" );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    public void ChromeModesCloseAndRefuseTheCard( string mode )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleQuickHelp )
            .Command( mode );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        s.Command( CommandNames.ToggleQuickHelp );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Contains( "Leave Presenter", s.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void PassthroughClosesTheCardAndRefusesReopeningIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleQuickHelp );

        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Assert.True( s.App.Passthrough );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        s.Command( CommandNames.ToggleQuickHelp );
        Assert.True( s.App.Passthrough );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode, CommandNames.ToggleQuickHelp )]
    [InlineData( CommandNames.EnterLineMode, CommandNames.ToggleQuickHelp )]
    [InlineData( CommandNames.EnterRectangleMode, CommandNames.ToggleQuickHelp )]
    [InlineData( CommandNames.EnterPenMode, CommandNames.DuplicateBoard )]
    [InlineData( CommandNames.EnterLineMode, CommandNames.DuplicateBoard )]
    [InlineData( CommandNames.EnterRectangleMode, CommandNames.DuplicateBoard )]
    public void OpeningWaitsForTheGestureWithoutLosingItsCommit( string tool, string command )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( tool )
            .Press( 300, 300 )
            .Move( 400, 400 )
            .Command( command );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        s.Release( );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );
        s.Command( command );
        if ( command == CommandNames.ToggleQuickHelp )
        {
            Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        }
        else
        {
            Assert.Equal( "Whiteboard (copy)", s.Session.Document.ActiveBoard.Name );
            Assert.Single( s.Scene.Shapes );
        }
    }

    [Fact]
    public void TheCardKeepsTypedTextAndConsumesOutsideDismissalWithoutDrawing( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "keep me" );

        s
            .Command( CommandNames.ToggleQuickHelp )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Enter );

        Assert.Equal( "keep me", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        s
            .Command( CommandNames.ToggleQuickHelp )
            .Press( 2, 300 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( 320, 240 )]
    [InlineData( 1280, 800 )]
    public void SmallOutputsScrollAndKeepTheCardInsideTheFreeArea( int width, int height )
    {
        var s = Scenario
            .Start( size: new( width, height ) )
            .Command( CommandNames.ToggleQuickHelp );

        var panel = s
            .App.Build( )
            .Single( node => node.Key.Owner == "help:panel" );

        Assert.InRange( panel.Bounds.Left, 0, width );
        Assert.InRange( panel.Bounds.Bottom, 0, height );
        s.Key( TestKeys.End );
        Assert.Contains( Rows( s ), row => row.Label == "Help" );
    }

    [Theory]
    [InlineData( "move", CommandNames.ToggleQuickHelp )]
    [InlineData( "selection:se", CommandNames.ToggleQuickHelp )]
    [InlineData( "selection:bend", CommandNames.ToggleQuickHelp )]
    [InlineData( "move", CommandNames.DuplicateBoard )]
    [InlineData( "selection:se", CommandNames.DuplicateBoard )]
    [InlineData( "selection:bend", CommandNames.DuplicateBoard )]
    public void TransformRefusalKeepsThePreviewCaptureAndItsSingleCommit( string handle, string command )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ArrowStyleCurved )
            .Command( handle == "selection:bend" ? "enter_arrow_mode" : "enter_rectangle_mode" )
            .Press( 300, 300 )
            .Move( 500, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var start = handle == "move"
            ? new Point2( 400, 300 )
            : s
                .App.Build( )
                .Single( node => node.Key.Owner == handle ).Bounds.Center;

        s
            .Press( start.X, start.Y )
            .Move( start.X + 60, start.Y + 40 );

        Assert.True( s.App.HasGesture );
        var session = s.Session;
        var capture = s.App.Router.Captured;
        Assert.Equal( RefusalReason.Busy, s.App.Availability( command )
            .Reason );

        s.Command( command );
        Assert.Same( session, s.Session );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        s.Release( );
        Assert.Equal( 2, s.UndoCount );
        Assert.True( s.App.Availability( command )
            .Available );
    }

    [Theory]
    [InlineData( "picker", "toggle_quick_help" )]
    [InlineData( "prompt", CommandNames.ToggleQuickHelp )]
    [InlineData( "preview", CommandNames.ToggleQuickHelp )]
    [InlineData( "board-editor", CommandNames.ToggleQuickHelp )]
    [InlineData( "picker", CommandNames.DuplicateBoard )]
    [InlineData( "prompt", CommandNames.DuplicateBoard )]
    [InlineData( "preview", CommandNames.DuplicateBoard )]
    [InlineData( "board-editor", CommandNames.DuplicateBoard )]
    public void ExclusiveModalsAndPropertyPreviewsRefuseWithoutChangingTheirOwner( string interaction, string command )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 300 )
            .Move( 400, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        StyleEditSession? edit = null;
        if ( interaction == "picker" )
        {
            s.App.OpenColorPicker( );
        }
        else if ( interaction == "prompt" )
        {
            s.Command( CommandNames.RenameScene );
        }
        else if ( interaction == "board-editor" )
        {
            s.Command( CommandNames.EditBoard );
        }
        else
        {
            edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( ) );
            Assert.True( edit.Preview( "width", new PropertyValue.Number( 20 ) ) );
        }

        var session = s.Session;
        var surfaces = s.Surfaces;
        Assert.Equal( RefusalReason.Busy, s.App.Availability( command )
            .Reason );

        s.Command( command );
        Assert.Same( session, s.Session );
        Assert.Equal( surfaces, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        edit?.Cancel( );
    }

    [Theory]
    [InlineData( CommandNames.ToggleQuickHelp )]
    [InlineData( CommandNames.DuplicateBoard )]
    public void AnUnfinishedCropKeepsItsOwnerAndDocumentOnRefusal( string command )
    {
        var seed = ImageEditingTests.ImageSession( );
        seed = BoardEdits.MovePage( seed, seed.Document.ActiveScene, BoardId.Whiteboard ).Value;

        var s = Scenario
            .Start( session: seed )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        Assert.Contains( "image-crop", s.Surfaces );
        var session = s.Session;
        s.Command( command );
        Assert.Contains( "image-crop", s.Surfaces );
        Assert.Same( session, s.Session );
        Assert.Equal( RefusalReason.Busy, s.App.Availability( command )
            .Reason );
    }

    private static IEnumerable<WidgetVisual> Rows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "help:", StringComparison.Ordinal ) )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( );
}
