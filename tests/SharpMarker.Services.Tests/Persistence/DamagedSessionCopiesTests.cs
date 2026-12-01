using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class DamagedSessionCopiesTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-damaged-copies-" );

    private string PathForSession => Path.Combine( _root.FullName, "drawing.wayscriber" );

    [Fact]
    public void ConfirmedDeletionKeepsTheSavedDrawingAndCollectsPrivatePixels( )
    {
        var (session, image, bytes) = SessionStoreTests.ImageSession( );
        using var store = new SessionStore( PathForSession );
        using var first = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [image] = bytes } ).Value!;
        using var second = store.Save( session, first.Revision ).Value!;
        File.WriteAllText( store.Path, "damaged drawing" );
        using var restored = store.Load( ).Value!;
        using var snapshot = restored with { Session = WithoutSavedWhiteboard( restored.Session ) };
        var shown = store.InspectDamagedCopies( );
        var copy = Assert.Single( shown.Copies );

        var removed = new SessionOperations( ).RemoveDamagedCopies( store, snapshot, shown );
        using var saved = removed.Active?.Value;

        Assert.True( removed.Success, removed.Error?.ToString( ) );
        Assert.False( File.Exists( copy.Path ) );
        Assert.False( File.Exists( Path.Combine( _root.FullName, saved!.AssetsDir, image.Sha256Hex ) ) );
        Assert.False( store.InspectDamagedCopies( ).NeedsAttention );
        using var root = store.Load( ).Value!;
        Assert.Equal( session.Info.Id, root.Session.Info.Id );
        Assert.Equal( session.Document.PagesOf( BoardId.Overlay ), root.Session.Document.PagesOf( BoardId.Overlay ) );
        Assert.Empty( root.Session.Document.PagesOf( BoardId.Whiteboard ) );
    }

    [Fact]
    public void ChangedCopiesRefuseDeletionBeforeAnyCopyIsRemoved( )
    {
        using var store = new SessionStore( PathForSession );
        using var saved = store.Save( Session.Create( ), 0 ).Value!;
        var first = WriteCopy( ".damaged-0123456789abcdef0123456789abcdef" );
        var second = WriteCopy( ".bak.damaged-0123456789abcdef0123456789abcdef" );
        var shown = store.InspectDamagedCopies( );
        File.WriteAllText( second, "a changed copy must be kept" );

        var refused = new SessionOperations( ).RemoveDamagedCopies( store, saved, shown );
        using var kept = refused.Active?.Value;

        Assert.Equal( SessionOperationError.SourceChanged, refused.Error );
        Assert.True( File.Exists( first ) );
        Assert.Equal( "a changed copy must be kept", File.ReadAllText( second ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void InspectionAndDeletionKeepUserNamedLookAlikesAndNewUnconfirmedCopies( )
    {
        using var store = new SessionStore( PathForSession );
        using var saved = store.Save( Session.Create( ), 0 ).Value!;
        var exact = WriteCopy( ".damaged-0123456789abcdef0123456789abcdef" );
        var lookAlike = WriteCopy( ".notes.damaged-0123456789abcdef0123456789abcdef" );
        var malformed = WriteCopy( ".damaged-my-kept-copy" );
        var directory = Directory.CreateDirectory( PathForSession + ".damaged-1123456789abcdef0123456789abcdef" );
        var link = PathForSession + ".damaged-2123456789abcdef0123456789abcdef";
        File.CreateSymbolicLink( link, lookAlike );
        var shown = store.InspectDamagedCopies( );
        Assert.Equal( exact, Assert.Single( shown.Copies ).Path );
        var later = WriteCopy( ".damaged-3123456789abcdef0123456789abcdef" );

        var removed = new SessionOperations( ).RemoveDamagedCopies( store, saved, shown );
        using var kept = removed.Active?.Value;

        Assert.True( removed.Success, removed.Error?.ToString( ) );
        Assert.False( File.Exists( exact ) );
        Assert.True( File.Exists( later ) );
        Assert.True( File.Exists( lookAlike ) );
        Assert.True( File.Exists( malformed ) );
        Assert.True( directory.Exists );
        Assert.NotNull( new FileInfo( link ).LinkTarget );
        Assert.True( removed.CleanupPending );
    }

    [Fact]
    public void AnUnconfirmedSessionSaveKeepsEveryDamagedCopy( )
    {
        using var ordinary = new SessionStore( PathForSession );
        using var saved = ordinary.Save( Session.Create( ), 0 ).Value!;
        var copy = WriteCopy( ".damaged-0123456789abcdef0123456789abcdef" );
        var shown = ordinary.InspectDamagedCopies( );
        var files = FileOperations.Durable with { FlushDirectory = _ => throw new IOException( "unconfirmed save" ) };
        using var failing = new SessionStore( PathForSession, files );

        var refused = new SessionOperations( files ).RemoveDamagedCopies( failing, saved, shown );
        using var kept = refused.Active?.Value;

        Assert.False( refused.Success );
        Assert.Equal( SaveError.Io, refused.SaveError );
        Assert.Equal( "damaged drawing", File.ReadAllText( copy ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnotherSessionOrAnEmptyConfirmationCannotDeleteCopies( bool empty )
    {
        using var store = new SessionStore( PathForSession );
        using var saved = store.Save( Session.Create( ), 0 ).Value!;
        var copy = WriteCopy( ".damaged-0123456789abcdef0123456789abcdef" );
        var shown = store.InspectDamagedCopies( );
        var invalid = empty ? shown with { Copies = [] } : shown with { SessionPath = PathForSession + ".other" };

        var refused = new SessionOperations( ).RemoveDamagedCopies( store, saved, invalid );

        Assert.Equal( SessionOperationError.SourceChanged, refused.Error );
        Assert.Null( refused.Active );
        Assert.Equal( "damaged drawing", File.ReadAllText( copy ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "MacKnownFailure" )]
    public void DeletionAndPostDeletionFlushFailuresAreNotReportedAsSuccess( bool afterDeletion )
    {
        using var ordinary = new SessionStore( PathForSession );
        using var saved = ordinary.Save( Session.Create( ), 0 ).Value!;
        var copy = WriteCopy( ".damaged-0123456789abcdef0123456789abcdef" );
        var shown = ordinary.InspectDamagedCopies( );
        var deleted = false;
        var files = FileOperations.Durable with
        {
            Delete = path =>
            {
                if ( path == copy && !afterDeletion )
                {
                    throw new IOException( "delete refused" );
                }

                File.Delete( path );
                deleted |= path == copy;
            },
            FlushDirectory = path =>
            {
                if ( deleted )
                {
                    throw new IOException( "deletion not confirmed" );
                }

                NativeFiles.FlushDirectory( path );
            }
        };
        using var failing = new SessionStore( PathForSession, files );

        var removed = new SessionOperations( files ).RemoveDamagedCopies( failing, saved, shown );
        using var active = removed.Active?.Value;

        Assert.False( removed.Success );
        Assert.Equal( afterDeletion ? SessionOperationError.SavedNotFlushed : SessionOperationError.Io, removed.Error );
        Assert.Equal( !afterDeletion, File.Exists( copy ) );
        using var root = ordinary.Inspect( ).Value;
        Assert.NotNull( root );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ACopyChangedWhileAnotherIsDeletedIsKept( )
    {
        using var ordinary = new SessionStore( PathForSession );
        using var saved = ordinary.Save( Session.Create( ), 0 ).Value!;
        var first = WriteCopy( ".bak.damaged-0123456789abcdef0123456789abcdef" );
        var changed = WriteCopy( ".damaged-0123456789abcdef0123456789abcdef" );
        var shown = ordinary.InspectDamagedCopies( );
        var files = FileOperations.Durable with
        {
            Delete = path =>
            {
                File.Delete( path );
                if ( path == first )
                {
                    File.WriteAllText( changed, "a repaired copy" );
                }
            }
        };
        using var guarded = new SessionStore( PathForSession, files );

        var refused = new SessionOperations( files ).RemoveDamagedCopies( guarded, saved, shown );
        using var active = refused.Active?.Value;

        Assert.Equal( SessionOperationError.SourceChanged, refused.Error );
        Assert.False( File.Exists( first ) );
        Assert.Equal( "a repaired copy", File.ReadAllText( changed ) );
    }

    private string WriteCopy( string suffix )
    {
        var path = PathForSession + suffix;
        File.WriteAllText( path, "damaged drawing" );

        return path;
    }

    private static Session WithoutSavedWhiteboard( Session session ) => session with
    {
        Document = session.Document with
        {
            Boards = [.. session.Document.Boards.Select( board => board.Id == BoardId.Whiteboard ? board with { Persist = false } : board )]
        }
    };

    public void Dispose( ) => _root.Delete( true );
}
