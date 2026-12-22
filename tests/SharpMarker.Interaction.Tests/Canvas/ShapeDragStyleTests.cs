using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeDragStyleTests
{
    [Theory]
    [InlineData( Modifiers.Ctrl, "Ctrl+R", typeof( RectangleShape ), "red" )]
    [InlineData( Modifiers.Ctrl | Modifiers.Shift, "Ctrl+Shift+B", typeof( ArrowShape ), "blue" )]
    public void ModifierColourKeysRestyleThePreviewAndOneUndoableShape( Modifiers mods, string key, Type kind, string colour )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.SetColorGreen );
        s.Press( 300, 300, mods ).Move( 420, 380, mods ).Key( key );

        var preview = Preview( s );
        Assert.IsType( kind, preview );
        Assert.Equal( DrawingColors.Named( colour ), preview.Style.Stroke );
        Assert.Equal( DrawingColors.Named( colour ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        Assert.DoesNotContain( "boards", s.Surfaces );

        s.Release( mods );
        Assert.Equal( preview, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "Ctrl+" )]
    [InlineData( "Shift+" )]
    [InlineData( "Ctrl+Shift+" )]
    public void EveryQuickColourKeyWinsOverItsModifiedCommandDuringAShapeDrag( string prefix )
    {
        var keys = new[] { "R", "G", "B", "Y", "O", "P", "W", "K" };
        var colours = new[] { "red", "green", "blue", "yellow", "orange", "pink", "white", "black" };
        var s = Scenario.StartCanvas( ).Command( CommandNames.EnterRectangleMode );
        s.Press( 300, 300 ).Move( 420, 380 );
        for ( var index = 0; index < keys.Length; index++ )
        {
            s.Key( prefix + keys[index] );
            Assert.True( s.App.HasGesture );
            Assert.Equal( DrawingColors.Named( colours[index] ), Preview( s ).Style.Stroke );
        }

        s.Release( );
        Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "Ctrl+" )]
    [InlineData( "Shift+" )]
    [InlineData( "Ctrl+Shift+" )]
    public void ThicknessKeysChangeTheHeldShapeAndSharedWidthInsteadOfFontSize( string prefix )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.EnterArrowMode );
        s.Press( 300, 300 ).Move( 420, 380 ).Key( prefix + "+" );
        Assert.Equal( 8.45f, Preview( s ).Style.Width, 3 );
        Assert.Equal( 8.45f, s.Session.Tools.StyleFor( Tool.Pen ).Width, 3 );

        s.Key( prefix + "-" ).Key( prefix + "-" );
        Assert.Equal( 3.55f, Preview( s ).Style.Width, 3 );
        Assert.Equal( 3.55f, s.Session.Tools.StyleFor( Tool.Pen ).Width, 3 );
        Assert.Equal( 20, s.Session.Tools.Text.Size );
        s.Release( );
        Assert.Equal( 3.55f, Assert.Single( s.Scene.Shapes ).Style.Width, 3 );
        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( Modifiers.None )]
    [InlineData( Modifiers.Ctrl )]
    [InlineData( Modifiers.Shift )]
    [InlineData( Modifiers.Ctrl | Modifiers.Shift )]
    public void WheelRestylesTheHeldShapeWithoutMovingThePointer( Modifiers mods )
    {
        var s = Scenario.StartCanvas( );
        s.Press( 300, 300, Modifiers.Ctrl ).Move( 420, 380 ).Scroll( 1, mods );
        Assert.Equal( 7, Preview( s ).Style.Width );
        Assert.Equal( 7, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 20, s.Session.Tools.Text.Size );
        s.Release( );
        Assert.Equal( 7, Assert.Single( s.Scene.Shapes ).Style.Width );
    }

    [Fact]
    public void CtrlShiftWheelOverTheArrowHintChangesWidthAndShiftAloneStillChangesText( )
    {
        var s = Scenario.StartCanvas( ).Move( 300, 300 );
        s.Scroll( 1, Modifiers.Ctrl | Modifiers.Shift );
        Assert.Equal( 7, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 20, s.Session.Tools.Text.Size );

        s.Scroll( 1, Modifiers.Shift );
        Assert.Equal( 7, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 22.45f, s.Session.Tools.Text.Size, 3 );
    }

    [Fact]
    public void AConfiguredColourSurvivesWidthChangesUntilAColourKeyAndReturnsOnTheNextDrag( )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Left = new( ) { CtrlDragColor = "blue" } } } };
        var s = Scenario.StartCanvas( config ).Command( CommandNames.SetColorRed );
        s.Press( 300, 300, Modifiers.Ctrl ).Move( 420, 380 ).Scroll( 1 );
        Assert.Equal( DrawingColors.Named( "blue" ), Preview( s ).Style.Stroke );
        s.Key( TestKeys.CtrlR );
        Assert.Equal( DrawingColors.Named( "red" ), Preview( s ).Style.Stroke );
        s.Release( );
        Assert.Equal( DrawingColors.Named( "red" ), Assert.Single( s.Scene.Shapes ).Style.Stroke );

        s.Press( 450, 300, Modifiers.Ctrl ).Move( 550, 380 ).Release( );
        Assert.Equal( DrawingColors.Named( "blue" ), s.Scene.Shapes[1].Style.Stroke );
        Assert.Equal( DrawingColors.Named( "red" ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
    }

    [Theory]
    [InlineData( CommandNames.EnterLineMode, typeof( LineShape ) )]
    [InlineData( CommandNames.EnterArrowMode, typeof( ArrowShape ) )]
    [InlineData( CommandNames.EnterRectangleMode, typeof( RectangleShape ) )]
    [InlineData( CommandNames.EnterEllipseMode, typeof( EllipseShape ) )]
    [InlineData( CommandNames.EnterPolygonMode, typeof( PolygonShape ) )]
    public void SelectedShapeToolsAlsoRestyleTheirHeldDrag( string tool, Type kind )
    {
        var s = Scenario.StartCanvas( ).Command( tool );
        s.Press( 300, 300 ).Move( 420, 380 ).Key( "Ctrl+Shift+B" ).Scroll( 1, Modifiers.Shift );
        var preview = Preview( s );
        Assert.IsType( kind, preview );
        Assert.Equal( DrawingColors.Named( "blue" ), preview.Style.Stroke );
        Assert.Equal( 7, preview.Style.Width );
        s.Release( );
        var committed = Assert.Single( s.Scene.Shapes );
        Assert.IsType( kind, committed );
        Assert.Equal( preview.Id, committed.Id );
        Assert.Equal( preview.Style, committed.Style );
    }

    [Fact]
    public void CancellingLeavesTheSharedStyleAndNoShapeOrHistory( )
    {
        var s = Scenario.StartCanvas( );
        s.Press( 300, 300, Modifiers.Ctrl ).Move( 420, 380 ).Key( "Ctrl+B" ).Scroll( 1 ).Key( TestKeys.Escape ).Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        Assert.False( s.App.HasGesture );
        Assert.Null( s.App.State.Overlay );
        Assert.Equal( DrawingColors.Named( "blue" ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
        Assert.Equal( 7, s.Session.Tools.StyleFor( Tool.Pen ).Width );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode )]
    [InlineData( CommandNames.EnterHighlighterMode )]
    [InlineData( CommandNames.ToggleShapePen )]
    public void FreehandKeepsItsPressStyleWhenDefaultsChange( string tool )
    {
        var s = Scenario.StartCanvas( ).Command( tool );
        var initial = s.Session.Tools.StyleFor( s.Session.Tools.CurrentTool );
        s.Press( 300, 300 ).Move( 350, 330 ).Key( TestKeys.B ).Scroll( 1 ).Move( 420, 380 ).Release( );

        var next = s.Session.Tools.StyleFor( s.Session.Tools.CurrentTool );
        Assert.Equal( initial, Assert.Single( s.Scene.Shapes ).Style );
        Assert.Equal( DrawingColors.Named( "blue" ), next.Stroke );
        Assert.Equal( initial.Width + 1, next.Width );
    }

    private static Shape Preview( Scenario s ) => Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<Shape>( ) );
}
