using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class DisplayReliabilityTests
{
    [AvaloniaFact]
    public void UnchangedDisplayNotificationKeepsDrawingAndContact( )
    {
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            BeginRectangle( session );
            panel.RefreshDisplays( );
            Assert.True( panel.IsDrawing );
            Assert.True( session.Controller.HasGesture );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void DrawWaitsForAFreshFrameBeforeTakingInput( )
    {
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { } );
        try
        {
            panel.Show( );
            Assert.True( panel.IsInkVisible );
            Assert.False( panel.IsDrawing );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void RepeatedVisibilitySizeAndScaleChangesKeepInkAndRetireTheOldTarget( )
    {
        using var host = new EditingTestHost( );
        host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        var drawing = host.Session.Snapshot.Document;
        var history = host.Session.Snapshot.Histories;
        for ( var cycle = 0; cycle < LifecycleCycles; cycle++ )
        {
            var oldTarget = host.Session.Target;
            var oldBitmap = host.Canvas.Bitmap!;
            host.Canvas.Pause( );
            Assert.False( host.Canvas.HasDeadline );
            host.Window.Hide( );
            host.Window.Width = CanvasWidth + cycle;
            host.Window.Height = CanvasHeight + cycle;
            var scale = cycle % 2 == 0 ? 2 : 1;
            host.Window.SetRenderScaling( scale );
            host.Window.Show( );
            host.Canvas.Resume( );
            EditingTestHost.Pump( );
            Assert.NotSame( oldTarget, host.Session.Target );
            Assert.Equal( 0, oldTarget!.Handle );
            Assert.NotSame( oldBitmap, host.Canvas.Bitmap );
            Assert.Throws<ObjectDisposedException>( ( ) => oldBitmap.Lock( ) );
            Assert.Equal( scale, host.Session.Scale );
            Assert.Same( drawing, host.Session.Snapshot.Document );
            Assert.Same( history, host.Session.Snapshot.Histories );
            Assert.True( host.Session.Target!.GetPixel( 80 * scale, 400 * scale ).Alpha > 0 );
        }

        host.Rectangle( new( 500, 450 ), new( 650, 550 ) );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.Length );
    }

    [AvaloniaFact]
    public void SettledStaticInkSchedulesNoFramesDuringTenSecondsOfIdleTime( )
    {
        var time = new IdleTimeProvider( );
        using var host = new EditingTestHost( time: time );
        host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        for ( var pass = 0; pass < IdleSettlingPasses; pass++ )
        {
            time.AdvanceSeconds( IdleSettleSeconds );
            host.Session.Handle( new Tick( host.Session.Now ) );
            host.Canvas.RequestFrame( );
            EditingTestHost.Pump( );
        }

        Assert.False( host.Canvas.HasDeadline );
        var frames = 0;
        host.Canvas.FramePresented += _ => frames++;
        for ( var second = 0; second < IdleObservationSeconds; second++ )
        {
            time.AdvanceSeconds( 1 );
            EditingTestHost.Pump( );
        }

        Assert.Equal( 0, frames );
        Assert.False( host.Canvas.HasDeadline );
    }

    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 1.25 )]
    [InlineData( 1.5 )]
    [InlineData( 2 )]
    public void ResizeThenScaleAndScaleThenResizeKeepFinalPixelsAndTextCaretAligned( double scale )
    {
        using var host = new EditingTestHost( );
        host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        host.Session.Execute( CommandNames.EnterTextMode );
        host.ClickAt( new( 400, 450 ) );
        host.Window.KeyTextInput( "Retina" );
        var client = new PreviewTextInputClient( host.Canvas, host.Session );
        client.Update( host.Session.Controller.Router.TextInput );
        var caret = client.CursorRectangle;
        host.Window.Width = CanvasWidth + 100;
        host.Window.Height = CanvasHeight + 100;
        EditingTestHost.Pump( );
        host.Window.SetRenderScaling( scale );
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );
        client.Update( host.Session.Controller.Router.TextInput );
        Assert.Equal( caret, client.CursorRectangle );
        Assert.Equal( ( int ) ((CanvasWidth + 100) * scale), host.Session.Target!.Width );
        Assert.True( host.Session.Target.GetPixel( ( int ) (80 * scale), ( int ) (400 * scale) ).Alpha > 0 );
        host.Window.SetRenderScaling( 1 );
        host.Window.Width = CanvasWidth;
        host.Window.Height = CanvasHeight;
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );
        Assert.Equal( CanvasWidth, host.Session.Target.Width );
        Assert.Equal( caret, client.CursorRectangle );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task HideAndPassThroughKeepTypedTextAndCheckpointItBeforeRestart( bool passThrough )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            session.Execute( CommandNames.EnterTextMode );
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
            session.Handle( new TextCommit( session.Now, "Keep this text", 0, 0 ) );
            if ( passThrough )
            {
                panel.PassThrough( );
                EditingTestHost.Pump( );
            }
            else
            {
                panel.HideOverlay( );
            }

            Assert.False( session.Controller.Router.AcceptsText );
            Assert.False( panel.IsDrawing );
            Assert.Equal( passThrough, panel.IsInkVisible );
            panel.CloseForSystemShutdown( );
            var defaultPath = AppPaths.ForProfile( directory.Root ).DefaultSession;
            using var store = new SharpMarker.Services.Persistence.SessionStore( defaultPath );
            var loaded = store.Load( allowMissingImages: true );
            using var stored = loaded.Value;
            Assert.True( loaded.Success );
            Assert.NotNull( stored );
            var text = Assert.Single( stored.Session.Document.Active.Shapes.OfType<TextShape>( ) );
            Assert.Equal( "Keep this text", text.Text );
            Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            await panel.SettingsSaved;
            panel.Close( );
        }
    }

    private static void BeginRectangle( PreviewSession session )
    {
        session.Execute( CommandNames.EnterRectangleMode );
        session.Handle( new PointerButton( session.Now, new( 400, 350 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 500, 450 ), PointerButtons.Left, Modifiers.None ) );
    }

    private const int LifecycleCycles = 10;

    private const int CanvasWidth = 1200;

    private const int CanvasHeight = 800;

    private const int IdleSettleSeconds = 30;

    private const int IdleSettlingPasses = 3;

    private const int IdleObservationSeconds = 10;

    private sealed class IdleTimeProvider : TimeProvider
    {
        private long _timestamp;

        public override long GetTimestamp( ) => _timestamp;

        internal void AdvanceSeconds( int seconds ) => _timestamp += seconds * TimestampFrequency;
    }
}
