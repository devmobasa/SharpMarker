using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Copy and Cut flash an accent outline around what they took, where the selection frame draws it, fading out in 350 ms. It is chrome only:
/// never in the document or its history, and a new copy, a modal surface, a page change or hiding the overlay ends it.
/// </summary>
public sealed partial class CopyFlashTests
{
    /// <summary>The gap between what was copied and the flash, in screen pixels.</summary>
    private const float Gap = 4;

    [Fact]
    public void CopyFlashesAnOutlineAroundTheCopiedShapesThatFadesOutIn350Milliseconds( )
    {
        var s = Drawing( );
        var selection = SelectionFrame( s );
        s.Key( TestKeys.CtrlC );
        Assert.Null( Flash( s ) );

        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, new CopiedShapes( s.Scene.Id, copy.Shapes, false, true ) );

        var flash = Flash( s )!;
        Assert.Equal( 1, flash.Opacity );
        AssertOutline( Box( selection ).Inflate( Gap ), flash.Outline );
        Assert.Equal( NodeLayer.Presentation, Assert.Single( s.App.Build( ), node => node.Payload is CopyFlashVisual )
            .Key.Layer );

        Assert.Equal( TimeSpan.FromMilliseconds( 16 ), s.App.NextDelay( ) );
        s.Advance( 175 );
        Assert.Equal( 0.5f, Flash( s )!.Opacity, 0.01f );

        s.Advance( 175 );
        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
        Assert.True( s.App.NextDelay( ) > TimeSpan.FromSeconds( 1 ), "Frames stop once the flash has gone." );
    }

    [Fact]
    public void CutFlashesWhereTheShapesWereAndAddsNothingButItsOwnUndoStep( )
    {
        var s = Drawing( );
        var selection = SelectionFrame( s );
        var shapes = s.Scene.Shapes;
        var undo = s.UndoCount;
        s.Key( TestKeys.CtrlX );

        var cut = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( cut, new CopiedShapes( s.Scene.Id, cut.Shapes, true, true ) );

        Assert.Empty( s.Scene.Shapes );
        AssertOutline( Box( selection ).Inflate( Gap ), Flash( s )!.Outline );
        Assert.Equal( undo + 1, s.UndoCount );

        s.Command( CommandNames.Undo );
        Assert.Equal( shapes, s.Scene.Shapes );
    }

    [Fact]
    public void TheFlashNeverEntersTheDocumentOrItsHistory( )
    {
        var s = Drawing( );
        var history = s.Session.Histories[s.Scene.Id];
        var document = s.Session.Document;
        Copy( s );

        Assert.NotNull( Flash( s ) );
        Assert.Same( history, s.Session.Histories[s.Scene.Id] );
        Assert.Same( document, s.Session.Document );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Layer <= NodeLayer.Document && node.Payload is CopyFlashVisual );
    }

    [Fact]
    public void TheFlashFollowsTheZoomInDocumentSpace( )
    {
        var s = Drawing( Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleWhiteboard ) );

        var world = Box( SelectionFrame( s ) );
        Copy( s );
        s.Command( CommandNames.ZoomIn );

        var viewport = s.App.State.Viewport;
        Assert.True( viewport.Zoom > 1 );
        var shown = Rect2.FromPoints( viewport.ToScreen( new Point2( world.Left, world.Top ) ), viewport.ToScreen( new Point2( world.Right, world.Bottom ) ) );
        AssertOutline( shown.Inflate( Gap ), Flash( s )!.Outline );
    }

    [Fact]
    public void ANewCopyRestartsTheFlash( )
    {
        var s = Drawing( );
        Copy( s );
        s.Advance( 200 );
        Assert.True( Flash( s )!.Opacity < 1 );

        Copy( s );

        Assert.Equal( 1, Flash( s )!.Opacity );
        Assert.Single( s.Surfaces, "copy-flash" );
    }

    [Fact]
    public void ChangingThePageEndsTheFlash( )
    {
        var s = Drawing( );
        Copy( s );
        s.Command( CommandNames.NewScene );

        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
    }

    [Fact]
    public void HidingTheOverlayEndsTheFlash( )
    {
        var s = Drawing( );
        Copy( s );
        s.App.Suspend( );

        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
    }

    [Fact]
    public void AModalSurfaceSuchAsTheEyedropperEndsTheFlashSoNoPickReadsIt( )
    {
        var s = Drawing( );
        Copy( s );
        s.Command( CommandNames.PickScreenColor );

        Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
    }

    [Fact]
    public void ACopyFinishingOnAnotherPageOrUnderAModalSurfaceDoesNotFlash( )
    {
        var s = Drawing( );
        s.Key( TestKeys.CtrlC );
        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        var scene = s.Scene.Id;
        s
            .Command( CommandNames.NewScene )
            .Complete( copy, new CopiedShapes( scene, copy.Shapes, false, true ) );

        Assert.Null( Flash( s ) );

        var picking = Drawing( );
        picking.Key( TestKeys.CtrlC );
        var picked = Assert.Single( picking.Effects.OfType<CopyShapes>( ) );
        picking
            .Command( CommandNames.PickScreenColor )
            .Complete( picked, new CopiedShapes( picking.Scene.Id, picked.Shapes, false, true ) );

        Assert.Null( Flash( picking ) );
    }

    [Fact]
    public void AFailedCopyDoesNotFlash( )
    {
        var s = Drawing( );
        s.Key( TestKeys.CtrlC );
        s.Complete( Assert.Single( s.Effects.OfType<CopyShapes>( ) ), OperationCompletion<ShapeClipboardResult>.Failed( "The clipboard could not be used" ) );

        Assert.Null( Flash( s ) );
    }

    [Fact]
    public void ACopyKeptInsideSharpMarkerStillFlashes( )
    {
        var s = Drawing( );
        s.Key( TestKeys.CtrlC );
        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, new CopiedShapes( s.Scene.Id, copy.Shapes, false, false ) );

        Assert.NotNull( Flash( s ) );
    }

    [Fact]
    public void CopyAsImageFlashesOnceItsPictureIsCopied( )
    {
        var s = Drawing( );
        var selection = SelectionFrame( s );
        s.Command( CommandNames.CopyShapesImage );
        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, OperationCompletion<ShapeClipboardResult>.Noted( WorkerNoticeId.SelectionImageCopied ) );

        AssertOutline( Box( selection ).Inflate( Gap ), Flash( s )!.Outline );

        var failing = Drawing( );
        failing.Command( CommandNames.CopyShapesImage );
        failing.Complete( Assert.Single( failing.Effects.OfType<CopyShapes>( ) ),
            OperationCompletion<ShapeClipboardResult>.Failed( WorkerNoticeId.SelectionCopyFailed ) );

        Assert.Null( Flash( failing ) );
    }

    [Fact]
    public void WithTheSettingOffNothingFlashesAndNoFramesAreAsked( )
    {
        var s = Drawing( Scenario.Start( Scenario.StillToolbar( new AppConfig { Overlay = new( ) { CopyFlash = false } } ) ) );
        Copy( s );

        Assert.Null( Flash( s ) );
        Assert.DoesNotContain( "copy-flash", s.Surfaces );
        Assert.True( s.App.NextDelay( ) > TimeSpan.FromSeconds( 1 ) );
    }

    [Fact]
    public void TheSettingDefaultsToOn( ) => Assert.True( new AppConfig( ).Overlay.CopyFlash );

    private static Scenario Drawing( Scenario? start = null ) => (start ?? Scenario.Start( Scenario.StillToolbar( ) ))
        .Command( CommandNames.EnterRectangleMode )
        .Press( 300, 200 )
        .Move( 360, 250 )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects );

    /// <summary>Copies the selection with Ctrl+C and completes the copy as published.</summary>
    private static void Copy( Scenario s )
    {
        s.Effects.Clear( );
        s
            .Key( TestKeys.CtrlC )
            .Key( TestKeys.CtrlC, false );

        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, new CopiedShapes( s.Scene.Id, copy.Shapes, false, true ) );
    }

    private static CopyFlashVisual? Flash( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<CopyFlashVisual>( )
        .SingleOrDefault( );

    private static SelectionFrameVisual SelectionFrame( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<SelectionFrameVisual>( )
        .Single( );

    /// <summary>The box an upright frame's corners span.</summary>
    private static Rect2 Box( SelectionFrameVisual frame ) => Rect2.FromPoints( frame.TopLeft, frame.BottomRight );

    private static void AssertOutline( Rect2 expected, SelectionFrameVisual outline )
    {
        AssertPoint( new( expected.Left, expected.Top ), outline.TopLeft );
        AssertPoint( new( expected.Right, expected.Top ), outline.TopRight );
        AssertPoint( new( expected.Right, expected.Bottom ), outline.BottomRight );
        AssertPoint( new( expected.Left, expected.Bottom ), outline.BottomLeft );
        Assert.Null( outline.RotateHandle );
    }

    private static void AssertPoint( Point2 expected, Point2 actual )
    {
        Assert.Equal( expected.X, actual.X, 0.01f );
        Assert.Equal( expected.Y, actual.Y, 0.01f );
    }
}
