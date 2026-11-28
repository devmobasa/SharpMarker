using SharpMarker.App;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    [Theory]
    [InlineData( SessionFileAction.Home )]
    [InlineData( SessionFileAction.New )]
    [InlineData( SessionFileAction.SaveAs )]
    [InlineData( SessionFileAction.Rename )]
    public void AnUnflushedDestinationKeepsTheSavedDrawingActive( SessionFileAction action )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-unflushed-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var target = Path.Combine( root.FullName, "Other.wayscriber" );
            using var store = new SessionStore( path );
            using var snapshot = store.Save( Drawn( ), 0 ).Value;
            Assert.NotNull( snapshot );
            var input = Input( root, action, path, snapshot, Session.Create( "Other" ), new( target, Named: true, Catalogued: false ) );
            input = input with
            {
                Request = input.Request with { Target = "Other" },
                Files = FailPublicationFlush( target )
            };

            using var delivery = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.False( delivery.Result.Success );
            Assert.Equal( SaveError.Io, delivery.Result.SaveError );
            Assert.False( delivery.Result.Created );
            var active = Assert.IsType<ActiveSession>( delivery.Result.Active );
            Assert.Equal( path, active.Path );
            Assert.Single( active.Value.Session.Document.Active.Shapes );
            Assert.True( File.Exists( target ) );
            SaveAfterFailedClear( delivery, path, SessionStorePolicy.Default );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static FileOperations FailPublicationFlush( string target )
    {
        var durable = FileOperations.Durable;
        var published = false;
        var failed = false;

        return durable with
        {
            Move = ( source, destination, replace ) =>
            {
                durable.Move( source, destination, replace );
                published |= destination == target;
            },
            FlushDirectory = folder =>
            {
                if ( published && !failed )
                {
                    failed = true;

                    throw new IOException( "Injected destination directory flush failure." );
                }

                durable.FlushDirectory( folder );
            }
        };
    }
}
