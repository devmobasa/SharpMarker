using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed class LifecycleShutdownTests
{
    [AvaloniaFact]
    public async Task SystemShutdownFinishesCommittedTextBeforeSavingAndDropsPreedit( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            panel.ToggleDrawing( );
            EditingTestHost.Pump( );
            session.Execute( CommandNames.EnterTextMode );
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
            session.Handle( new TextCommit( session.Now, "Keep typed text", 0, 0 ) );
            session.Handle( new TextPreedit( session.Now, "未確定", 3, 3 ) );
            var before = session.Snapshot.Histories[session.Snapshot.Document.ActiveScene].Undo.Length;

            panel.CloseForSystemShutdown( );
            panel.CloseForSystemShutdown( );

            var defaultPath = AppPaths.ForProfile( directory.Root ).DefaultSession;
            using var store = new SessionStore( defaultPath );
            var loaded = store.Load( allowMissingImages: true );
            using var stored = loaded.Value;
            Assert.True( loaded.Success );
            Assert.NotNull( stored );
            var text = Assert.Single( stored.Session.Document.Active.Shapes.OfType<TextShape>( ) );
            Assert.Equal( "Keep typed text", text.Text );
            Assert.Equal( before + 1, stored.Session.Histories[stored.Session.Document.ActiveScene].Undo.Length );
            Assert.False( panel.IsInkVisible );
            Assert.False( File.Exists( directory.File( LegacyCheckpointImporter.PrimaryFile ) ) );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void DisposalInsideAFrameCallbackCannotRearmADeadlineOrAcceptInput( )
    {
        var session = new PreviewSession( );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = PreviewSizes.Width, Height = PreviewSizes.Height, Content = canvas };
        try
        {
            window.Show( );
            canvas.Resume( );
            EditingTestHost.Pump( );
            canvas.FramePresented += _ => canvas.Dispose( );
            session.Execute( CommandNames.EnterTextMode );
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
            session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
            canvas.RequestFrame( );
            EditingTestHost.Pump( );

            canvas.Resume( );
            Assert.False( canvas.Drawing );
            Assert.False( canvas.HasDeadline );
            Assert.Null( session.Target );
        }
        finally
        {
            window.Close( );
        }
    }
}
