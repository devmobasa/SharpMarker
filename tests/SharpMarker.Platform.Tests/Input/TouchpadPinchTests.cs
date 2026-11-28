using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TouchpadPinchTests
{
    [Theory]
    [InlineData( false, 2u )]
    [InlineData( true, 3u )]
    public void PinchZoomsAroundThePointerIgnoresOtherAxesAndSettles( bool gestures, uint fingers )
    {
        var app = Controller( gestures: gestures );
        using var client = Client( app );
        var anchor = app.State.Viewport.ToScene( new( 100, 120 ) );
        client.Server.Gestures.Begin( fingers, "A" );
        client.Roundtrip( );
        Assert.True( app.IsViewGestureActive );
        client.Server.Gestures.Update( 1.5f, 80, -60, 90 );
        client.Roundtrip( );
        Assert.Equal( 1.5f, app.State.Viewport.Zoom );
        Assert.Equal( new Point2( 100, 120 ), app.State.Viewport.ToScreen( anchor ) );
        var view = app.State.Viewport;
        client.Server.Gestures.Update( 1.5f, -40, 100, -45 );
        client.Roundtrip( );
        Assert.Equal( view, app.State.Viewport );
        Assert.Contains( app.Build( ), node => node.Payload is WidgetVisual { Label: "150%" } );
        client.Server.Gestures.Update( 2 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        Assert.Equal( 2, app.State.Viewport.Zoom );
        Assert.False( app.IsViewGestureActive );
        Assert.Empty( app.State.Scene.Shapes );
        Assert.Null( client.Server.Failure );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CanceledEndAndEscapeRestoreTheStartingViewAndSpendTheRemainingUpdates( bool escape )
    {
        var app = Controller( );
        using var client = Client( app );
        var before = app.State.Viewport;
        client.Server.Gestures.Begin( outputName: "A" );
        client.Server.Gestures.Update( 2 );
        client.Roundtrip( );
        Assert.Equal( 2, app.State.Viewport.Zoom );
        if ( escape )
        {
            client.Server.EnterKeyboard( "A" );
            client.Server.Key( 1, true );
        }
        else
        {
            client.Server.Gestures.End( canceled: true );
        }

        client.Roundtrip( );
        Assert.Equal( before, app.State.Viewport );
        Assert.False( app.IsViewGestureActive );
        if ( escape )
        {
            client.Server.Gestures.Update( 3 );
            client.Server.Gestures.End( );
            client.Roundtrip( );
            Assert.Equal( before, app.State.Viewport );
        }
    }

    [Fact]
    public void LimitsAndSnapUseTheTouchscreenHysteresis( )
    {
        var app = Controller( );
        using var client = Client( app );
        client.Server.Gestures.Begin( outputName: "A" );
        Update( 20, 8 );
        Update( 10, 4 );
        Update( 0.1f, 1 );
        client.Server.Gestures.End( );
        client.Server.Gestures.Begin( outputName: "A" );
        Update( 1.039f, 1 );
        Update( 1.05f, 1.046875f );
        Update( 1.019f, 1 );
        client.Server.Gestures.End( );
        client.Roundtrip( );

        void Update( float scale, float expected )
        {
            client.Server.Gestures.Update( scale );
            client.Roundtrip( );
            Assert.Equal( expected, app.State.Viewport.Zoom, 5 );
        }
    }

    [Theory]
    [InlineData( "text", false )]
    [InlineData( "eyedropper", false )]
    [InlineData( "crop", false )]
    [InlineData( "measure", false )]
    [InlineData( "text", true )]
    [InlineData( "eyedropper", true )]
    [InlineData( "crop", true )]
    [InlineData( "measure", true )]
    public void EveryBlockedModeRefusesAdmissionAndFurtherUpdates( string mode, bool duringPinch )
    {
        var app = Controller( board: mode != "crop", session: mode == "crop" ? ImageSession( ) : null );
        using var client = Client( app );
        if ( duringPinch )
        {
            client.Server.Gestures.Begin( outputName: "A" );
            client.Server.Gestures.Update( 1.5f );
            client.Roundtrip( );
            Assert.True( app.IsViewGestureActive );
        }

        switch ( mode )
        {
            case "text":
                app.Execute( CommandNames.EnterTextMode );
                client.Server.LeftButton( true );
                client.Server.LeftButton( false );
                client.Roundtrip( );
                Assert.NotNull( app.Router.TextInput );

                break;
            case "eyedropper":
                app.OpenColorPicker( );
                app.BeginEyedropper( );
                Assert.Contains( app.State.Surfaces.Items, surface => surface.Id.Value == "eyedropper" );

                break;
            case "crop":
                app.Execute( CommandNames.EnterSelectMode );
                app.Execute( CommandNames.SelectAllObjects );
                app.Execute( CommandNames.CropImage );
                Assert.Contains( app.State.Surfaces.Items, surface => surface.Id.Value == "image-crop" );

                break;
            case "measure":
                app.Execute( CommandNames.ToggleMeasure );
                Assert.Contains( app.State.Surfaces.Items, surface => surface.Id.Value == "measure" );

                break;
        }

        var before = app.State.Viewport;
        if ( !duringPinch )
        {
            client.Server.Gestures.Begin( outputName: "A" );
        }

        client.Server.Gestures.Update( 2 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        Assert.Equal( before, app.State.Viewport );
        Assert.False( app.IsViewGestureActive );
    }

    [Theory]
    [InlineData( false, 2u )]
    [InlineData( true, 1u )]
    public void PinchNeedsTwoFingersAndItsOwnSettingEvenWithTouchscreenGesturesOn( bool enabled, uint fingers )
    {
        var app = Controller( gestures: true, enabled: enabled );
        using var client = Client( app );
        var before = app.State.Viewport;
        client.Server.Gestures.Begin( fingers, "A" );
        client.Server.Gestures.Update( 2 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        Assert.Equal( before, app.State.Viewport );
        Assert.False( app.IsViewGestureActive );
    }

    [Fact]
    public void MissingGlobalBindsNothingAndOrdinaryPointerInputStillDraws( )
    {
        var app = Controller( );
        using var client = new TouchFrameClient( input => app.Handle( input ) );
        Assert.DoesNotContain( client.Server.Requests, request => request.Contains( "pointer_gest", StringComparison.Ordinal ) );
        client.Server.EnterPointer( 100, 120, "A" );
        client.Server.LeftButton( true );
        client.Server.MovePointer( 150, 150 );
        client.Server.LeftButton( false );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );
        Assert.Equal( 1, app.State.Viewport.Zoom );
        Assert.Null( client.Server.Failure );
    }

    [Fact]
    public void LiveDesktopWaitsForPixelsBeforePublishingZoomWithTouchGesturesOff( )
    {
        var app = Controller( board: false );
        var effects = new List<Effect>( );
        using var client = Client( app, effects );
        client.Server.Gestures.Begin( outputName: "A" );
        client.Server.Gestures.Update( 2 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        var capture = Assert.Single( effects.OfType<CaptureBackground>( ) );
        Assert.Equal( 1, app.State.Viewport.Zoom );
        Assert.True( app.IsViewGestureActive );
        var frozen = new FrozenBackground( new( new string( 'a', 64 ) ), true );
        OperationCompletion<FrozenCaptured> completion = new FrozenCaptured( app.State.Scene.Id, frozen, new byte[] { 1 } );
        app.Handle( new Completed( TimeProvider.System.GetTimestamp( ), capture.Operation, completion ) );
        Assert.Equal( 2, app.State.Viewport.Zoom );
        Assert.Equal( frozen, app.State.Viewport.Frozen );
        Assert.False( app.IsViewGestureActive );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LosingThePointerOrGlobalCancelsAndReleasesThePinch( bool global )
    {
        var app = Controller( );
        using var client = Client( app );
        var before = app.State.Viewport;
        client.Server.Gestures.Begin( outputName: "A" );
        client.Server.Gestures.Update( 2 );
        client.Roundtrip( );
        Assert.Equal( 2, app.State.Viewport.Zoom );
        if ( global )
        {
            client.Server.RemoveGlobal( 113 );
        }
        else
        {
            client.Server.SeatCapabilities( 2 );
        }

        client.Roundtrip( );
        client.Roundtrip( );
        Assert.Equal( before, app.State.Viewport );
        Assert.False( app.IsViewGestureActive );
        Assert.Contains( "zwp_pointer_gesture_pinch_v1/0", client.Server.Requests );
        Assert.Null( client.Server.Failure );
    }

    [Fact]
    public void ViewCommandsSpendThePinchAndReloadOnlyAffectsTheNextBegin( )
    {
        var time = new ManualTimeProvider( );
        var app = Controller( time: time );
        using var client = Client( app, time: time );
        client.Server.Gestures.Begin( outputName: "A" );
        client.Server.Gestures.Update( 2 );
        client.Roundtrip( );
        app.ApplyConfiguration( app.State.Config with { Touch = new( ) { TouchpadPinch = false } } );
        client.Server.Gestures.Update( 3 );
        client.Roundtrip( );
        Assert.Equal( 3, app.State.Viewport.Zoom );
        app.Execute( CommandNames.ResetZoom );
        time.Advance( TimeSpan.FromMilliseconds( 200 ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        client.Server.Gestures.Update( 4 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        Assert.Equal( 1, app.State.Viewport.Zoom );
        Assert.False( app.IsViewGestureActive );
        client.Server.Gestures.Begin( outputName: "A" );
        client.Server.Gestures.Update( 2 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        Assert.Equal( 1, app.State.Viewport.Zoom );
        Assert.False( app.IsViewGestureActive );
    }

    [Fact]
    public void TheSharedInputGuardRefusesPinchWithoutStoppingReplay( )
    {
        var app = Controller( );
        using var client = Client( app );
        for ( var index = 0; index < 3; index++ )
        {
            client.Server.EnterPointer( 100 + index * 30, 80, "A" );
            client.Server.LeftButton( true );
            client.Server.MovePointer( 120 + index * 30, 100 );
            client.Server.LeftButton( false );
            client.Roundtrip( );
        }

        app.Execute( CommandNames.ReplayDrawing );
        var replay = app.State.ShownScene;
        Assert.NotSame( app.State.Scene, replay );
        var before = app.State.Viewport;
        client.Server.Gestures.Begin( outputName: "A" );
        client.Server.Gestures.Update( 2 );
        client.Server.Gestures.End( );
        client.Roundtrip( );
        Assert.Equal( before, app.State.Viewport );
        Assert.Same( replay, app.State.ShownScene );
        Assert.False( app.IsViewGestureActive );
    }

    private static TouchFrameClient Client( InteractionController app, List<Effect>? effects = null, TimeProvider? time = null )
    {
        var client = new TouchFrameClient( input =>
        {
            var result = app.Handle( input );
            effects?.AddRange( result.Effects );
        }, time, pointerGestures: true );

        client.Server.EnterPointer( 100, 120, "A" );
        client.Roundtrip( );
        client.Roundtrip( );
        Assert.Contains( "bind zwp_pointer_gestures_v1 v3", client.Server.Requests );
        Assert.Contains( "zwp_pointer_gestures_v1.get_pinch_gesture", client.Server.Requests );
        Assert.DoesNotContain( client.Server.Requests, request => request.Contains( "swipe", StringComparison.Ordinal ) ||
            request.Contains( "hold_gesture", StringComparison.Ordinal ) );

        return client;
    }

    private static InteractionController Controller( bool gestures = false, bool enabled = true, bool board = true,
        Session? session = null, TimeProvider? time = null )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false }, Touch = new( ) { Gestures = gestures, TouchpadPinch = enabled } };
        var app = new InteractionController( config, time ?? TimeProvider.System, new TestTextLayout( ), new( 400, 240 ), session );
        if ( board )
        {
            app.Execute( CommandNames.ToggleWhiteboard );
        }

        return app;
    }

    private static Session ImageSession( )
    {
        var session = Session.Create( );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 400, 200, 100 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = asset.Id,
            Placement = new( new( 100, 120 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Image ),
            Size = new( 200, 100 )
        };

        return session with
        {
            Document = session.Document with
            {
                Assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( asset.Id, asset ),
                Scenes = [session.Document.Scenes[0] with { Shapes = [image], Background = new BoardBackground( BoardColors.Whiteboard ) }]
            }
        };
    }
}
