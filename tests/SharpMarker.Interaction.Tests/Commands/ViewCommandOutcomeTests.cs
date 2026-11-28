using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Zoom commands and the help-only pointer gestures. Gesture rows describe modifier drags and wheel input, so they are proven by
/// performing that gesture through the router rather than by a key.
/// </summary>
public sealed class ViewCommandOutcomeTests
{
    private static readonly Point2 Anchor = new( 400, 300 );

    [Theory]
    [InlineData( "Ctrl+Alt+-" )]
    [InlineData( "Ctrl+Alt+_" )]
    public void ZoomOutKeyDividesTheZoomByOnePointTwoAroundThePointerAndIsRefusedAtOne( string key )
    {
        var s = Scenario
            .Start( )
            .Move( Anchor.X, Anchor.Y );

        s.PressDefaultKey( CommandNames.ZoomOut, key );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( "Only while zoomed", s.App.State.Notices.Text );

        s
            .Key( TestKeys.CtrlAltEqual )
            .Key( TestKeys.CtrlAltEqual );

        Assert.Equal( 1.44f, s.App.State.Viewport.Zoom, 4 );

        s.PressDefaultKey( CommandNames.ZoomOut, key );

        Assert.Equal( 1.2f, s.App.State.Viewport.Zoom, 4 );
        AssertAnchored( s );
    }

    [Fact]
    public void CtrlAltZeroReturnsToUnzoomedUnpannedViewAndClearsTheFrozenImage( )
    {
        var s = Scenario
            .Start( )
            .Move( 600, 450 )
            .Key( TestKeys.CtrlAltEqual )
            .Key( TestKeys.CtrlAltEqual );

        Assert.True( s.App.State.Viewport.Zoom > 1 );
        var clears = s
            .Effects.OfType<ClearFrozenAsset>( )
            .Count( );

        s.PressDefaultKey( CommandNames.ResetZoom, "Ctrl+Alt+0" );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( new Point2( 123, 45 ), s.App.State.Viewport.ToScene( new Point2( 123, 45 ) ) );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Equal( clears + 1, s
            .Effects.OfType<ClearFrozenAsset>( )
            .Count( ) );
    }

    [Fact]
    public void CtrlAltScrollZoomsByOnePointOnePerNotchAroundThePointer( )
    {
        var s = Scenario
            .Start( )
            .Move( Anchor.X, Anchor.Y );

        s.Scroll( 2, Modifiers.Ctrl | Modifiers.Alt );

        Assert.Equal( 1.21f, s.App.State.Viewport.Zoom, 4 );
        AssertAnchored( s );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        s.Scroll( -2, Modifiers.Ctrl | Modifiers.Alt );

        Assert.Equal( 1, s.App.State.Viewport.Zoom, 4 );
    }

    [Theory]
    [InlineData( CommandNames.DrawFreehand, Modifiers.None, false, typeof( StrokeShape ) )]
    [InlineData( CommandNames.DrawLine, Modifiers.Shift, false, typeof( LineShape ) )]
    [InlineData( CommandNames.DrawRectangle, Modifiers.Ctrl, false, typeof( RectangleShape ) )]
    [InlineData( CommandNames.DrawEllipse, Modifiers.None, true, typeof( EllipseShape ) )]
    [InlineData( CommandNames.DrawArrow, Modifiers.Ctrl | Modifiers.Shift, false, typeof( ArrowShape ) )]
    public void PenModifierDragDrawsTheShapeNamedByItsHelpRowAndKeepsThePen( string command, Modifiers mods, bool tab, Type expected )
    {
        var s = Scenario.Start( );
        Assert.Empty( s.App.Commands.Get( command )
            .Specification.DefaultBindings );

        if ( tab )
        {
            s.Key( TestKeys.Tab );
        }

        s
            .Press( 200, 200, mods )
            .Move( 260, 230, mods )
            .Move( 300, 260, mods )
            .Release( mods );

        if ( tab )
        {
            s.Key( TestKeys.Tab, pressed: false );
        }

        var shape = Assert.Single( s.Scene.Shapes );
        Assert.IsType( expected, shape );
        Assert.Equal( new Point2( 200, 200 ), shape.Placement.Origin );
        Assert.Equal( 1, s.UndoCount );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void WheelChangesPenThicknessByOnePixelPerNotchWithUpIncreasing( )
    {
        var s = Scenario
            .Start( )
            .Move( Anchor.X, Anchor.Y );

        s.Scroll( 1 );

        Assert.Equal( 7, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s.Scroll( -3 );

        Assert.Equal( 4, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( 20, s.Session.Tools.Text.Size );
    }

    [Fact]
    public void ShiftWheelChangesTextSizeByTheThicknessStepPerNotch( )
    {
        var s = Scenario
            .Start( )
            .Move( Anchor.X, Anchor.Y );

        s.Scroll( 1, Modifiers.Shift );

        Assert.Equal( 22.45f, s.Session.Tools.Text.Size, 3 );

        s.Scroll( -2, Modifiers.Shift );

        Assert.Equal( 17.55f, s.Session.Tools.Text.Size, 3 );
        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );
    }

    // The scene point under the pointer stays under the pointer.
    private static void AssertAnchored( Scenario s )
    {
        var scene = s.App.State.Viewport.ToScene( Anchor );
        Assert.Equal( Anchor.X, scene.X, 3 );
        Assert.Equal( Anchor.Y, scene.Y, 3 );
    }
}
