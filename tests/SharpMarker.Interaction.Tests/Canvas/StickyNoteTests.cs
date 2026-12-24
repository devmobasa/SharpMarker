using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class StickyNoteTests
{
    private static readonly Rgba SoftYellow = new( 255, 240, 140 );

    private static readonly Rgba Pink = new( 255, 200, 218 );

    private static readonly Rgba Blue = new( 196, 226, 255 );

    private static readonly Rgba Green = new( 200, 238, 190 );

    private static readonly Rgba Purple = new( 222, 208, 255 );

    [Fact]
    public void PlacingANoteOpensTheEditorAndCommitsOneReadablePaddedTextShape( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterStickyNoteMode );

        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.EnterStickyNoteMode ) );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.EnterTextMode ) );
        Assert.Contains( "● Sticky note", s.DisplayText( ), StringComparison.Ordinal );

        s
            .Press( 200, 150 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Contains( s.Effects, effect => effect is EnableTextInput { CursorRect: not null } );
        var draft = Assert.IsType<TextShape>( s.App.Widgets.TypedShape );
        Assert.Equal( SoftYellow, draft.TextStyle.Background );
        Assert.Empty( s.Scene.Shapes );

        s
            .Text( "Buy milk" )
            .Key( TestKeys.Enter );

        var note = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( "Buy milk", note.Text );
        Assert.Equal( new Rgba( 32, 33, 36 ), note.Style.Stroke );
        Assert.Equal( 1, note.Style.Opacity );
        Assert.Equal( SoftYellow, note.TextStyle.Background );
        Assert.False( note.TextStyle.Halo );
        Assert.Equal( 220, note.WrapWidth );

        // Fixed test metrics: 20 px lines, so 10 px padding around a card at least three lines tall, starting at the press.
        var card = s.App.State.Kinds.WorldBounds( note, s.App.State.ShapeContext );
        Assert.Equal( 200, card.Left, 3 );
        Assert.Equal( 150, card.Top, 3 );
        Assert.Equal( 3 * 20 + 2 * 10, card.Height, 3 );
        Assert.Equal( 8 * 10 + 2 * 10, card.Width, 3 );
        Assert.Equal( "Sticky note", s
            .Session.Histories[s.Scene.Id]
            .Undo[^1].Label );

        Assert.Equal( 1, s.UndoCount );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.False( s.App.State.StickyNoteArmed );
    }

    [Fact]
    public void UndoRemovesAPlacedNoteInOneStepAndRedoRestoresIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 300, 200 )
            .Release( )
            .Text( "Ship " )
            .Text( "it" )
            .Key( TestKeys.Escape );

        var note = Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );

        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.Redo );
        Assert.Equal( note, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void ClickingOutsideFinishesTheNoteAndPlacesTheNextWhileAnEmptyNoteIsDiscarded( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 100, 100 )
            .Release( )
            .Text( "First" )
            .Press( 500, 400 )
            .Release( );

        Assert.Equal( "First", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        var next = Assert.IsType<TextShape>( s.App.Widgets.TypedShape );
        Assert.Equal( SoftYellow, next.TextStyle.Background );
        var card = s.App.State.Kinds.WorldBounds( next, s.App.State.ShapeContext );
        Assert.Equal( 500, card.Left, 3 );
        Assert.Equal( 400, card.Top, 3 );

        s.Key( TestKeys.Escape );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
    }

    [Fact]
    public void TextAndStickyNoteSwitchWhilePressingTheActiveModesKeyAgainReturnsToPen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Command( CommandNames.EnterStickyNoteMode );

        Assert.True( s.App.State.StickyNoteArmed );

        s.Command( CommandNames.EnterTextMode );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.False( s.App.State.StickyNoteArmed );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.EnterTextMode ) );

        s
            .Command( CommandNames.EnterStickyNoteMode )
            .Command( CommandNames.EnterStickyNoteMode );

        Assert.True( s.App.State.StickyNoteArmed );
        s.Key( "N" );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.False( s.App.State.StickyNoteArmed );

        s
            .Command( CommandNames.EnterStickyNoteMode )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( );

        Assert.Null( Assert.IsType<TextShape>( s.App.Widgets.TypedShape )
            .TextStyle.Background );
    }

    [Fact]
    public void NoteColorsChooseTheNextNoteRecolorTheTypedNoteAndRecolorSelectedText( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NoteColorPink );

        Assert.True( s.App.State.StickyNoteArmed );
        Assert.Equal( Pink, s.App.State.NextNoteColor );

        s
            .Press( 150, 150 )
            .Release( );

        Assert.Equal( Pink, Assert.IsType<TextShape>( s.App.Widgets.TypedShape )
            .TextStyle.Background );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:note-blue" );

        s
            .Press( chip.Bounds.Center.X, chip.Bounds.Center.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( Blue, Assert.IsType<TextShape>( s.App.Widgets.TypedShape )
            .TextStyle.Background );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:note-blue" && node.Payload is WidgetVisual { Checked: true } );

        s
            .Text( "Call Sam" )
            .Key( TestKeys.Enter );

        Assert.Equal( Blue, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Background );

        Assert.Equal( 1, s.UndoCount );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.NoteColorGreen );

        var note = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( Green, note.TextStyle.Background );
        Assert.Equal( "Call Sam", note.Text );
        Assert.Equal( 2, s.UndoCount );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        Assert.False( s.App.State.StickyNoteArmed );

        s.Command( CommandNames.Undo );
        Assert.Equal( Blue, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Background );
    }

    [Fact]
    public void ThePropertiesBackgroundRowAndNoteChoicesRecolorAndRemoveTheCard( )
    {
        var s = Scenario
            .Start( size: new( 800, 1200 ) )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 120, 120 )
            .Release( )
            .Text( "Agenda" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Move( 400, 60 )
            .Command( CommandNames.OpenSelectionProperties );

        var row = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:background" );

        Assert.True( row.Payload is WidgetVisual { Kind: WidgetKind.ColorField, Label: "Colour", Detail: "#FFF08C" } );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "properties:section:background" );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker:palette:2" );

        s
            .Press( swatch.Bounds.Center.X, swatch.Bounds.Center.Y )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Equal( new Rgba( 64, 156, 255 ), Background( s ) );
        Assert.Equal( 2, s.UndoCount );

        Click( s, "properties:note-purple" );
        Assert.Equal( Purple, Background( s ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "properties:note-purple" && node.Payload is WidgetVisual { Checked: true } );

        Click( s, "properties:clear-background" );
        Assert.Null( Background( s ) );
        Assert.Equal( 4, s.UndoCount );
        Assert.Equal( "Agenda", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void TheAdvancedToolbarTheTextStyleRowTheInsertMenuThePaletteAndNArmNoteMode( )
    {
        var advanced = new AppConfig { Toolbar = new( ) { Layout = ToolbarLayout.Advanced } };
        var s = Scenario.Start( advanced, size: new( 1600, 900 ) );
        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:tool.sticky-note" );

        Assert.Equal( "tool.sticky-note", Assert.IsType<WidgetVisual>( button.Payload )
            .IconKey );

        s
            .Press( button.Bounds.Center.X, button.Bounds.Center.Y )
            .Release( );

        Assert.True( s.App.State.StickyNoteArmed );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:note-yellow" && node.Payload is WidgetVisual { Checked: true } );

        var text = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode );

        Click( text, "toolbar:sticky-note" );
        Assert.True( text.App.State.StickyNoteArmed );

        var menu = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        ClickRow( menu, label => label.StartsWith( "Insert", StringComparison.Ordinal ) );
        ClickRow( menu, label => label == "Sticky note" );
        Assert.True( menu.App.State.StickyNoteArmed );

        var palette = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "sticky" )
            .Key( TestKeys.Enter );

        Assert.True( palette.App.State.StickyNoteArmed );

        var key = Scenario
            .Start( )
            .Key( "N" );

        Assert.True( key.App.State.StickyNoteArmed );
    }

    [Fact]
    public void RepeatingTheLastObjectActionGivesAnotherTextTheSameNoteBackground( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 150, 150 )
            .Release( )
            .Text( "one" )
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterTextMode )
            .Press( 150, 300 )
            .Release( )
            .Text( "two" )
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterSelectMode )
            .Press( 160, 140 )
            .Release( )
            .Command( CommandNames.NoteColorOrange );

        Assert.Equal( [new Rgba( 255, 214, 165 ), null], s.Scene.Shapes.Select( shape => (( TextShape ) shape).TextStyle.Background ) );

        s
            .Press( 160, 290 )
            .Release( )
            .Command( CommandNames.RepeatLastObjectAction );

        Assert.All( s.Scene.Shapes, shape => Assert.Equal( new Rgba( 255, 214, 165 ), (( TextShape ) shape).TextStyle.Background ) );
        Assert.Equal( 4, s.UndoCount );
    }

    [Theory]
    [InlineData( "yellow", 255, 240, 140 )]
    [InlineData( "orange", 255, 214, 165 )]
    [InlineData( "pink", 255, 200, 218 )]
    [InlineData( "purple", 222, 208, 255 )]
    [InlineData( "blue", 196, 226, 255 )]
    [InlineData( "green", 200, 238, 190 )]
    public void EveryNoteColorCommandPlacesASoftNoteThatKeepsDarkInk( string key, byte red, byte green, byte blue )
    {
        var s = Scenario
            .Start( )
            .Command( "note_color_" + key )
            .Press( 200, 200 )
            .Release( )
            .Text( key )
            .Key( TestKeys.Enter );

        var note = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( new Rgba( red, green, blue ), note.TextStyle.Background );
        Assert.Equal( new Rgba( 32, 33, 36 ), note.Style.Stroke );
    }

    [Fact]
    public void EveryNoteColorHasACatalogueCommand( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var owners = catalog.Matches( new KeyEvent( 0, KeyCode.N, "n", true, false, Modifiers.None ) );

        Assert.Empty( catalog.BindingIssues );
        Assert.Collection( owners,
            owner => Assert.Equal( CommandNames.QuestionMarkNote, owner.Name ),
            owner => Assert.Equal( CommandNames.EnterStickyNoteMode, owner.Name ) );

        foreach ( var color in SharpMarker.Domain.Kinds.StickyNotes.Colors )
        {
            var command = catalog.Get( "note_color_" + color.Key );
            Assert.Equal( "Note colour: " + color.Name, command.Label );
            Assert.True( command.Specification.AllowDuringTextInput );
        }
    }

    private static Rgba? Background( Scenario s ) => Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).TextStyle.Background;

    private static void Click( Scenario s, string owner )
    {
        var node = s
            .App.Build( )
            .Single( item => item.Key.Owner == owner );

        s
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }

    private static void ClickRow( Scenario s, Func<string, bool> label )
    {
        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual visual && label( visual.Label ) );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );
    }
}
