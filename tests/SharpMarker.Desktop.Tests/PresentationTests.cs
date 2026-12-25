using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class PresentationTests
{
    [Fact]
    public void DamageCopiesOutwardWithIndependentStridesAndErasedAlpha( )
    {
        byte[] source = new byte[SourceStride * Height];
        byte[] destination = Enumerable.Repeat( ( byte ) 99, DestinationStride * Height ).ToArray( );
        source[4] = 25;
        var copied = DamageCopy.Copy( source, SourceStride, destination, DestinationStride, Width, Height, new( 1.2f, 0.2f, 1.3f, 0.3f ) );
        Assert.Equal( 4, copied );
        Assert.Equal( ( byte ) 25, destination[4] );
        Assert.Equal( ( byte ) 0, destination[7] );
        Assert.Equal( ( byte ) 99, destination[0] );
        Assert.Equal( ( byte ) 99, destination[8] );
        Assert.Equal( ( byte ) 99, destination[DestinationStride + 4] );
        Assert.Equal( ( byte ) 99, destination[DestinationStride - 1] );
        Assert.Equal( 0, DamageCopy.Copy( source, SourceStride, destination, DestinationStride, Width, Height, null ) );
        Assert.Equal( 0, DamageCopy.Copy( source, SourceStride, destination, DestinationStride, Width, Height, new( 99, 99, 100, 100 ) ) );
        Assert.Equal( Width * Height * 4, DamageCopy.Copy( source, SourceStride, destination, DestinationStride, Width, Height, null, initialize: true ) );
        Assert.Equal( ( byte ) 0, destination[DestinationStride + 4] );
        Assert.Equal( ( byte ) 99, destination[DestinationStride - 1] );
    }

    [Fact]
    public void DisjointDamageCopiesOnlyItsRegionsUnlessInitializing( )
    {
        var source = Enumerable.Repeat( ( byte ) 25, SourceStride * Height ).ToArray( );
        var destination = new byte[DestinationStride * Height];
        var bounds = new Rect2( 0, 0, Width, Height );
        var copied = DamageCopy.CopyRegions( source, SourceStride, destination, DestinationStride, Width, Height,
            bounds, [new( 0, 0, 1, 1 ), new( 2, 1, 3, 2 )], initialize: false );
        Assert.Equal( 8, copied );
        Assert.Equal( ( byte ) 25, destination[0] );
        Assert.Equal( ( byte ) 0, destination[4] );
        Assert.Equal( ( byte ) 25, destination[DestinationStride + 8] );
        Assert.Equal( Width * Height * 4, DamageCopy.CopyRegions( source, SourceStride, destination, DestinationStride, Width, Height,
            bounds, [new( 0, 0, 1, 1 ), new( 2, 1, 3, 2 )], initialize: true ) );
        Assert.Equal( ( byte ) 25, destination[4] );
        Assert.Equal( ( byte ) 0, destination[DestinationStride - 1] );
    }

    [Fact]
    public void RealComposerPreservesInkThenErasesItAndSurvivesTargetRetirement( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 600, 400 ), 2 );
        session.Render( );
        DrawRectangle( session );
        var frame = session.Render( );
        Assert.NotNull( frame.DeviceDamage );
        Assert.True( session.Target!.GetPixel( 320, 400 ).Alpha > 0, "Rectangle left edge must be painted at 2x." );
        Assert.Equal( ( byte ) 0, session.Target.GetPixel( 40, 400 ).Alpha );
        session.Execute( CommandNames.Undo );
        session.Render( );
        Assert.Equal( ( byte ) 0, session.Target.GetPixel( 320, 400 ).Alpha );
        session.Resize( new( 640, 480 ), 1 );
        DrawRectangle( session );
        session.Render( );
        Assert.True( session.Target!.GetPixel( 160, 200 ).Alpha > 0 );
    }

    [Fact]
    public void RepeatedUnavailableUpdateChecksStillAllowDrawing( )
    {
        using var session = new PreviewSession( );
        session.Execute( CommandNames.CheckUpdates );
        Assert.Contains( "unavailable", session.Notice );
        session.Execute( CommandNames.CheckUpdates );
        Assert.Contains( PreviewBuild.BuildName, session.Notice );
        DrawRectangle( session );
        Assert.Single( session.Controller.State.Scene.Shapes );
    }

    [Fact]
    public void CancellationDoesNotConnectNextStrokeAndExitOnlyRequestsHide( )
    {
        // A fixed clock: time passing after the cancel lets chrome return under the next press, which would take it.
        using var session = new PreviewSession( new PreviewSessionServices { Time = new ReadinessTestTime( ) } );
        session.Execute( CommandNames.EnterRectangleMode );
        session.Handle( new PointerButton( session.Now, new( 20, 20 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 80, 80 ), PointerButtons.Left, Modifiers.None ) );
        session.CancelInput( );
        Assert.False( session.Controller.HasGesture );
        DrawRectangle( session );
        Assert.Single( session.Controller.State.Scene.Shapes );
        var hidden = false;
        session.HideRequested += ( ) => hidden = true;
        session.Execute( CommandNames.Exit );
        Assert.True( hidden );
        Assert.Single( session.Controller.State.Scene.Shapes );
    }

    private static void DrawRectangle( PreviewSession session )
    {
        session.Execute( CommandNames.EnterRectangleMode );
        session.Handle( new PointerButton( session.Now, new( 160, 160 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 360, 300 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 360, 300 ), MouseButton.Left, false, Modifiers.None ) );
    }

    private const int Width = 3;

    private const int Height = 2;

    private const int SourceStride = 16;

    private const int DestinationStride = 20;
}
