using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

/// <summary>
/// A session file that does not open does not keep Wayscriber from starting. It begins with an empty session at a new path, says on a lasting
/// card which file did not open and why, and never writes to that file.
/// </summary>
[Collection( "Native overlay" )]
public sealed class UnopenedSessionTests
{
    [Fact]
    public void AFileOfANewerVersionStaysAsItIsWhileANewSessionIsDrawnInAndSaved( )
    {
        string? failed = null;
        using var app = new Daemon( save: true, prepare: ( paths, _ ) => WriteNewerSchema( failed = paths.DefaultSession ) );
        Assert.NotNull( failed );
        var before = File.ReadAllBytes( failed );
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        LastingFailureTests.Show( app );

        AssertCard( app );
        Assert.NotEqual( failed, persistence.ActivePath );
        Draw( app );
        app.Sessions.Observe( );
        app.Sessions.Finish( TimeSpan.FromSeconds( 20 ), ( _, _ ) => Task.CompletedTask );

        Assert.True( File.Exists( persistence.ActivePath ) );
        Assert.Equal( before, File.ReadAllBytes( failed ) );
        Assert.DoesNotContain( Directory.GetFiles( Path.GetDirectoryName( failed )!, "default.wayscriber.*" ), path => path != failed && IsNotLock( path ) );
        AssertCard( app );
    }

    [Fact]
    public void TheCardOffersSessionsAndLeavesOnceAnotherSessionIsOpen( )
    {
        using var app = new Daemon( save: true, prepare: ( paths, _ ) => WriteNewerSchema( paths.DefaultSession ) );
        LastingFailureTests.Show( app );
        AssertCard( app );
        LastingFailureTests.Click( app, "Open sessions" );
        Assert.Contains( app.Controller.State.Surfaces.Items, surface => surface.Id.Value == "sessions" );
        AssertCard( app );

        CreateSession( app, "Next" );

        Assert.DoesNotContain( "Not opened", LastingFailureTests.Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void AFolderInPlaceOfTheFileDoesNotStopTheStartEither( )
    {
        string? failed = null;
        using var app = new Daemon( save: true, prepare: ( paths, _ ) => Directory.CreateDirectory( failed = paths.DefaultSession ) );

        LastingFailureTests.Show( app );

        Assert.Contains( "default.wayscriber", LastingFailureTests.Text( app ), StringComparison.Ordinal );
        Assert.Contains( "Not opened", LastingFailureTests.Text( app ), StringComparison.Ordinal );
        Assert.True( Directory.Exists( failed ) );
    }

    [Fact]
    public void ASessionAnotherInstanceHoldsStillRefusesTheStart( )
    {
        IDisposable? held = null;
        try
        {
            Assert.Throws<InvalidOperationException>( ( ) =>
            {
                using var app = new Daemon( save: true, prepare: ( paths, _ ) => held = SessionStore.TryAcquireOwnership( paths.DefaultSession ) );
            } );
        }
        finally
        {
            held?.Dispose( );
        }
    }

    private static void WriteNewerSchema( string path )
    {
        using ( var store = new SessionStore( path ) )
        {
            Assert.True( store.Save( Session.Create( ), 0 ).Success );
        }

        var newer = System.Text.RegularExpressions.Regex.Replace( File.ReadAllText( path ), "\"schemaVersion\"\\s*:\\s*\\d+", "\"schemaVersion\":99" );
        File.WriteAllText( path, newer );
    }

    private static bool IsNotLock( string path ) => !path.EndsWith( ".lock", StringComparison.Ordinal );

    private static void AssertCard( Daemon app )
    {
        var text = LastingFailureTests.Text( app );
        Assert.Contains( "default.wayscriber Not opened: the session requires a newer version", text, StringComparison.Ordinal );
        Assert.Contains( "The file is unchanged and a new session was started", text, StringComparison.Ordinal );
    }

    private static void Draw( Daemon app )
    {
        app.Controller.Handle( new PointerButton( 0, new( 200, 100 ), MouseButton.Left, true, Modifiers.None ) );
        app.Controller.Handle( new PointerMoved( 1, new( 260, 130 ), PointerButtons.Left, Modifiers.None ) );
        app.Controller.Handle( new PointerButton( 2, new( 260, 130 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( app.Controller.State.Scene.Shapes );
    }

    private static void CreateSession( Daemon app, string name )
    {
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        var operation = app.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
        app.Dispatch( new SessionFileRequest( operation.Id, SessionFileAction.New, name, app.Controller.PersistenceSnapshot ) );
        app.DrainUntil( ( ) => Path.GetFileNameWithoutExtension( persistence.ActivePath ) == name );
    }
}
