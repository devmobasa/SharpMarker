using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Hosting.Tests;

public sealed partial class SessionPersistenceTests
{
    [Theory]
    [InlineData( CommandNames.EnterStickyNoteMode, Tool.Text, true, false )]
    [InlineData( CommandNames.EnterStickyNoteMode, Tool.Text, true, true )]
    [InlineData( CommandNames.EnterSelectMode, Tool.Select, false, false )]
    [InlineData( CommandNames.ToggleLaserPointer, Tool.Pen, false, false )]
    public void AutosaveAndFinalRecoveryStoreTheUnderlyingToolWhileTheHoldRemainsLive( string command, Tool expected, bool note, bool failPrimary )
    {
        using var directory = new TestDirectory( );
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var clock = new ManualTimeProvider( );
        if ( failPrimary )
        {
            // A directory at the primary file path is a real publication failure; recovery still has a usable private parent.
            Directory.CreateDirectory( directory.Path );
        }

        using var owner = new SessionPersistence( directory.Path, clock, result => queue.Post( result ) );
        var app = new InteractionController( new AppConfig( ), clock, new TestTextLayout( ), new( 800, 600 ) );
        app.Execute( command );
        owner.Start( app.PersistenceSnapshot );
        Barrel( app, true );
        var snapshot = app.PersistenceSnapshot;
        Assert.Equal( Tool.Eraser, app.State.Session.Tools.CurrentTool );
        Assert.Equal( expected, snapshot.Tools.CurrentTool );
        Assert.Same( snapshot, app.PersistenceSnapshot );
        owner.Observe( snapshot );
        Assert.False( owner.Dirty );

        app.Execute( CommandNames.SetDrawingThickness, 20f );
        snapshot = app.PersistenceSnapshot;
        Assert.Same( snapshot, app.PersistenceSnapshot );
        Assert.NotSame( snapshot, app.State.Session );
        var explicitSave = Assert.Single( app
            .Execute( CommandNames.SaveSession )
            .Effects.OfType<SaveSession>( ) );
        Assert.Same( snapshot, explicitSave.Snapshot );
        owner.Observe( snapshot );
        clock.Advance( TimeSpan.FromSeconds( 6 ) );
        Assert.True( owner.Due( gesture: false ) );
        owner.Save( snapshot );
        owner.Wait( );
        queue.Drain( Accept );
        var path = directory.Path;
        if ( failPrimary )
        {
            var recovery = owner.Finish( app.PersistenceSnapshot, ( ) => queue.Drain( Accept ), TimeSpan.FromSeconds( 2 ) );
            Assert.NotNull( recovery );
            path = recovery;
        }

        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value;
        Assert.NotNull( saved );
        AssertSavedAndRestoredMode( app, saved.Session, expected, note );

        void Accept( OwnerResult result )
        {
            using ( result )
            {
                owner.Accept( Assert.IsType<SaveCompleted>( result ) );
            }
        }
    }

    private static void AssertSavedAndRestoredMode( InteractionController app, Session saved, Tool expected, bool note )
    {
        Assert.Equal( expected, saved.Tools.CurrentTool );
        Assert.Equal( 20, saved.Tools.StyleFor( Tool.Eraser ).Width );
        var restarted = new InteractionController( new AppConfig( ), TimeProvider.System, new TestTextLayout( ), new( 800, 600 ), saved );
        Assert.Equal( expected, restarted.State.Session.Tools.CurrentTool );
        Assert.False( restarted.State.StickyNoteArmed );
        Assert.Equal( PresentationMode.None, restarted.PresentationMode );
        Barrel( app, false );
        Assert.Equal( expected, app.State.Session.Tools.CurrentTool );
        Assert.Equal( note, app.State.StickyNoteArmed );
    }

    private static void Barrel( InteractionController app, bool pressed ) =>
        app.Handle( new PointerButton( 0, new( 100, 200 ), MouseButton.StylusSecondary, pressed, Modifiers.None ) );
}
