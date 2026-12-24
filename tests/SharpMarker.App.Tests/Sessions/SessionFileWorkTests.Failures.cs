using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    /// <summary>
    /// A New whose name is taken, after the current session was changed elsewhere and so saved as a conflict copy, hands back that copy,
    /// which is not a session the New made.
    /// </summary>
    [Fact]
    public void ARefusedNewHandsBackTheConflictCopyAsNoNewSession( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-session-new-conflict-" );
        try
        {
            var path = Path.Combine( root.FullName, "Current.wayscriber" );
            using var store = new SessionStore( path );
            using var original = store.Save( Session.Create( "Current" ), 0 ).Value;

            Assert.NotNull( original );
            Assert.True( store.Save( original.Session, original.Revision )
                .Success );

            var sessions = Path.Combine( root.FullName, "sessions" );
            Directory.CreateDirectory( sessions );
            Assert.True( new SessionOperations( ).Create( Path.Combine( sessions, "Taken.wayscriber" ) )
                .Success );

            var input = new SessionFileInput( new( new( 1 ), SessionFileAction.New, "Taken", original.Session ), path, original,
                new Dictionary<AssetId, byte[]>( ), sessions, new( Path.Combine( root.FullName, "catalogue.json" ) ), Session.Create( "New default" ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            var result = delivered.Result;
            using var active = result.Active?.Value;

            Assert.Equal( (SessionOperationError.DestinationExists, true, false), (result.Error!.Value, result.ConflictCopy, result.Created) );
            Assert.NotEqual( original.Session.Info.Id, active!.Session.Info.Id );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AFailedCurrentSaveRefusesTheSwitchAndCancellationDoesNotWrite( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-session-refusal-" );
        try
        {
            var source = Path.Combine( root.FullName, "Current.wayscriber" );
            var destination = Path.Combine( root.FullName, "Other.wayscriber" );
            using var other = new SessionStore( destination );
            using var saved = other.Save( Session.Create( "Other" ), 0 ).Value;

            Assert.NotNull( saved );
            var current = Session.Create( "Current" );
            using var snapshot = new StoredSession( current, 0, "Current.assets", DateTimeOffset.UtcNow );
            var input = new SessionFileInput( new( new( 1 ), SessionFileAction.Open, destination, current ), source, snapshot,
                new Dictionary<AssetId, byte[]>( ), root.FullName, new( Path.Combine( root.FullName, "catalogue.json" ) ) );

            using var canceled = new CancellationTokenSource( );
            canceled.Cancel( );
            Assert.Throws<OperationCanceledException>( ( ) => SessionFileWork.Run( input, canceled.Token ) );
            Assert.False( File.Exists( source ) );
            Directory.CreateDirectory( source );
            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            var result = delivered.Result;
            using var active = result.Active?.Value;
            Assert.False( result.Success );
            Assert.Null( active );
            using var restored = other.Load( ).Value;

            Assert.Equal( saved.Session.Info.Id, restored!.Session.Info.Id );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void HideAdoptsARenameAlreadyPublishedBeforeItsCompletionWasHandled( )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-next-hide-rename-" );
        try
        {
            var source = Path.Combine( root.FullName, "Current.wayscriber" );
            var destination = Path.Combine( root.FullName, "Renamed.wayscriber" );
            var scenario = Scenario.Start( );
            scenario.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );
            scenario
                .Command( CommandNames.OpenSessionPanel )
                .Key( TestKeys.ArrowDown )
                .Key( TestKeys.ArrowDown )
                .Key( TestKeys.ArrowDown )
                .Key( TestKeys.ArrowDown )
                .Key( TestKeys.Enter )
                .Text( "Renamed" )
                .Key( TestKeys.Enter );

            var request = Assert.Single( scenario.Effects.OfType<SessionFileRequest>( ) );
            Assert.Equal( SessionFileAction.Rename, request.Action );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var persistence = new SessionPersistence( source, TimeProvider.System, result => queue.Post( result ) );
            persistence.Start( scenario.Session );
            using var snapshot = persistence.RetainSnapshot( scenario.Session );
            using var delivered =
                SessionFileWork.Run(
                    new( request, source, snapshot, persistence.PendingAssets, root.FullName, new( Path.Combine( root.FullName, "catalogue.json" ) ) ),
                    TestContext.Current.CancellationToken );

            var result = delivered.Result;
            using var active = result.Active!.Value;
            Assert.True( result.Success );
            Assert.False( File.Exists( source ) );
            scenario.Effects.AddRange( scenario.App.Suspend( )
                .Effects );

            scenario.Advance( 40000 );
            scenario.Complete( request, new SessionFileResolved( active.Session, true, true, "Renamed" ) );
            Assert.Single( scenario.Effects.OfType<SessionFileAccepted>( ) );
            persistence.PrepareAdoption( result.Active.Path, delivered.TakeOwnership( ) );
            persistence.Adopt( result.Active );
            Assert.True( NativeFiles.IsLocked( source + ".active.lock" ) );
            delivered.Dispose( );
            Assert.False( NativeFiles.IsLocked( source + ".active.lock" ) );
            Assert.True( NativeFiles.IsLocked( destination + ".active.lock" ) );
            persistence.Observe( scenario.Session );
            persistence.Save( scenario.Session, force: true );
            persistence.Wait( );
            queue.Drain( completed =>
            {
                using ( completed )
                {
                    Assert.Null( persistence.Accept( Assert.IsType<SaveCompleted>( completed ) ) );
                }
            } );

            Assert.False( File.Exists( source ) );
            using var reader = new SessionStore( destination );
            using var restored = reader.Load( ).Value;

            Assert.Equal( scenario.Session.Info.Id, restored!.Session.Info.Id );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
