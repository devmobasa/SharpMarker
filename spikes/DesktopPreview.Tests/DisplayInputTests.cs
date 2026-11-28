using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using NativeMouseButton = Avalonia.Input.MouseButton;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DisplayInputTests
{
    [Fact]
    public void OnlyTheKeyboardOwnerCanStartOneContactAndButtonsKeepTheirOwner( )
    {
        var input = Input( out var left, out var right );
        var mouse = new object( );
        var other = new object( );
        var point = new Point2( 400, 350 );

        Assert.True( input.OwnsKeyboard( left ) );
        Assert.False( input.OwnsKeyboard( right ) );
        Assert.False( input.TryButton( right, other, MouseButton.Left, pressed: true, point, out _ ) );
        Assert.True( input.TryButton( left, mouse, MouseButton.Left, pressed: true, point, out _ ) );
        Assert.False( input.TryButton( left, mouse, MouseButton.Left, pressed: true, point, out _ ) );
        Assert.False( input.TryButton( left, other, MouseButton.Right, pressed: true, point, out _ ) );
        Assert.False( input.SelectKeyboard( right ) );
        Assert.True( input.TryButton( left, mouse, MouseButton.Right, pressed: true, point, out _ ) );

        Assert.True( input.TryButton( left, mouse, MouseButton.Right, pressed: false, point, out _ ) );
        Assert.True( input.HasContact );
        Assert.True( input.TryButton( left, mouse, MouseButton.Left, pressed: false, point, out _ ) );
        Assert.False( input.HasContact );
        Assert.True( input.SelectKeyboard( right ) );
        Assert.True( input.OwnsKeyboard( right ) );
    }

    [Fact]
    public void CapturedMotionAndReleaseUseTheOwnersTransformAcrossMixedScaleAndNegativeOrigin( )
    {
        var input = Input( out var left, out var right );
        var mouse = new object( );
        Assert.True( input.TryButton( left, mouse, MouseButton.Left, pressed: true, new( 900, 400 ), out _ ) );

        var across = new Point2( 30, 450 );
        var target = Assert.IsType<PreviewInputOutput>( input.PointerTarget( right, mouse, buttonsHeld: true ) );
        Assert.Same( left, target );
        Assert.Equal( new Point2( 980, 400 ), target.MapFrom( right, across ) );
        Assert.True( input.TryButton( right, mouse, MouseButton.Left, pressed: false, across, out var end ) );
        Assert.Equal( new Point2( 980, 400 ), end );
        Assert.False( input.HasContact );
        Assert.Null( input.PointerTarget( right, mouse ) );
    }

    [AvaloniaFact]
    public void GeometryChangeCancelsOnceAndRejectsOldMotionReleaseAndCaptureLoss( )
    {
        using var session = new PreviewSession( );
        var input = Input( out var left, out var right );
        var mouse = new object( );
        session.Resize( new Size2( 960, 720 ), 1.5f );
        session.Execute( CommandNames.EnterRectangleMode );
        DeliverButton( session, input, left, mouse, new( 400, 350 ), pressed: true );
        DeliverMotion( session, input, left, mouse, new( 500, 430 ) );
        Assert.True( session.Controller.HasGesture );

        var resized = Left with { LayoutScale = 2, BackingScale = 2 };
        Assert.True( input.Reconcile( [resized, Right] ) );
        session.Handle( new PointerCanceled( session.Now ) );
        Assert.False( input.Reconcile( [resized, Right] ) );
        Assert.False( session.Controller.HasGesture );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        Assert.Same( right, input.Output( Right.Id ) );
        var revised = Assert.IsType<PreviewInputOutput>( input.Output( Left.Id ) );
        Assert.True( revised.Revision > left.Revision );
        Assert.True( input.SelectKeyboard( revised ) );

        Assert.Null( input.PointerTarget( left, mouse, buttonsHeld: true ) );
        Assert.Null( input.PointerTarget( revised, mouse, buttonsHeld: true ) );
        Assert.False( input.TryButton( left, mouse, MouseButton.Left, pressed: false, new( 500, 430 ), out _ ) );
        Assert.False( input.CancelCapture( left, mouse ) );
    }

    [Fact]
    public void UnplugReleasesTheOwnerButKeepsUnchangedSurfacesAndRejectsAReusedHandle( )
    {
        var input = Input( out var left, out var right );
        var mouse = new object( );
        Assert.True( input.TryButton( left, mouse, MouseButton.Left, pressed: true, new( 400, 350 ), out _ ) );
        Assert.True( input.Reconcile( [Right] ) );
        Assert.Null( input.KeyboardOwner );
        Assert.Null( input.Output( Left.Id ) );
        Assert.True( input.SelectKeyboard( right ) );
        Assert.False( input.Reconcile( [Left, Right] ) );
        Assert.True( input.Output( Left.Id )!.Revision > left.Revision );
        Assert.False( input.SelectKeyboard( left ) );
        Assert.True( input.OwnsKeyboard( right ) );
    }

    [AvaloniaFact]
    public void DrawingAfterAnOwnershipTransferSharesTheSameDocumentAndUndoHistory( )
    {
        using var session = new PreviewSession( );
        var input = Input( out var left, out var right );
        var mouse = new object( );
        session.Resize( new Size2( 960, 720 ), 1.5f );
        session.Execute( CommandNames.EnterRectangleMode );
        DrawRectangle( session, input, left, mouse );
        var first = Assert.Single( session.Snapshot.Document.Active.Shapes );

        Assert.True( input.SelectKeyboard( right ) );
        session.Apply( session.Controller.ResizeViewport( new Size2( 1920, 1080 ), new Vector2( 960, 0 ) ) );
        DrawRectangle( session, input, right, mouse );
        var shapes = session.Snapshot.Document.Active.Shapes;
        Assert.Equal( 2, shapes.Length );
        Assert.Equal( first.Placement.Origin + new Vector2( 960, 0 ), shapes[1].Placement.Origin );

        session.Execute( CommandNames.Undo );
        Assert.Equal( first, Assert.Single( session.Snapshot.Document.Active.Shapes ) );
        session.Execute( CommandNames.Undo );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public void WindowsPreviewCancelsARealCanvasGestureWhenItsSelectedGeometryIsReplaced( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.SupportsPreferredOutput = true;
        host.Displays.Items = [Left, Right];
        host.Panel.RefreshDisplays( );
        host.Panel.SelectDisplay( Left.Id );
        host.Draw( );
        var window = host.Displays.Window!;
        host.Session.Execute( CommandNames.EnterRectangleMode );
        window.MouseDown( new( 400, 350 ), NativeMouseButton.Left );
        window.MouseMove( new( 500, 430 ) );
        Assert.True( host.Session.Controller.HasGesture );

        host.Displays.Items = [Left with { LayoutScale = 2, BackingScale = 2 }, Right];
        host.Panel.RefreshDisplays( );
        Assert.False( host.Panel.IsDrawing );
        Assert.False( host.Session.Controller.HasGesture );
        window.MouseUp( new( 500, 430 ), NativeMouseButton.Left );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );

        host.Draw( );
        window.MouseDown( new( 350, 325 ), NativeMouseButton.Left );
        window.MouseMove( new( 460, 450 ) );
        window.MouseUp( new( 460, 450 ), NativeMouseButton.Left );
        Assert.Single( host.Session.Snapshot.Document.Active.Shapes );
    }

    private static PreviewDisplayInput Input( out PreviewInputOutput left, out PreviewInputOutput right )
    {
        var input = new PreviewDisplayInput( );
        Assert.False( input.Reconcile( [Left, Right] ) );
        left = Assert.IsType<PreviewInputOutput>( input.Output( Left.Id ) );
        right = Assert.IsType<PreviewInputOutput>( input.Output( Right.Id ) );
        Assert.True( input.SelectKeyboard( left ) );

        return input;
    }

    private static void DrawRectangle( PreviewSession session, PreviewDisplayInput input, PreviewInputOutput output, object mouse )
    {
        DeliverButton( session, input, output, mouse, new( 400, 350 ), pressed: true );
        DeliverMotion( session, input, output, mouse, new( 500, 430 ) );
        DeliverButton( session, input, output, mouse, new( 500, 430 ), pressed: false );
    }

    private static void DeliverButton( PreviewSession session, PreviewDisplayInput input, PreviewInputOutput output, object mouse, Point2 local, bool pressed )
    {
        Assert.True( input.TryButton( output, mouse, MouseButton.Left, pressed, local, out var position ) );
        session.Handle( new PointerButton( session.Now, position, MouseButton.Left, pressed, Modifiers.None ) );
        session.Handle( new PointerFrame( session.Now ) );
    }

    private static void DeliverMotion( PreviewSession session, PreviewDisplayInput input, PreviewInputOutput output, object mouse, Point2 local )
    {
        var owner = Assert.IsType<PreviewInputOutput>( input.PointerTarget( output, mouse, buttonsHeld: true ) );
        session.Handle( new PointerMoved( session.Now, owner.MapFrom( output, local ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerFrame( session.Now ) );
    }

    private static readonly PreviewDisplay Left = new( 1, "Left", new( -1440, -150, 1440, 1080 ), 1.5, 1.5 )
    {
        OutputName = @"\\.\DISPLAY1"
    };

    private static readonly PreviewDisplay Right = new( 2, "Right", new( 0, 0, 1920, 1080 ), 1, 1, true )
    {
        OutputName = @"\\.\DISPLAY2"
    };
}
