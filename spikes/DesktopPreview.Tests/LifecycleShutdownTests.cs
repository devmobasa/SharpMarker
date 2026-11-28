using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecycleShutdownTests
{
    [AvaloniaFact]
    public async Task SystemShutdownFinishesCommittedTextBeforeRecoveryAndDropsPreedit( )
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

            await using var store = PreviewRecoveryStore.Open( directory.Root );
            var recovered = store.Load( ).Snapshot;
            Assert.NotNull( recovered );
            var text = Assert.Single( recovered.Drawing.Document.Active.Shapes.OfType<TextShape>( ) );
            Assert.Equal( "Keep typed text", text.Text );
            Assert.Equal( before + 1, recovered.Drawing.Histories[recovered.Drawing.Document.ActiveScene].Undo.Length );
            Assert.True( recovered.HasChanges );
            Assert.False( panel.IsInkVisible );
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
