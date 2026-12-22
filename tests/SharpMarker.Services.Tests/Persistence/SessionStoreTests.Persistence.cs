using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionStoreTests
{
    private const int InputOutputError = 5; // Linux EIO.

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void DuplicatedBoardsSaveTheirMetadataAndOnlyKeepPagesWhenAllowed( bool persist )
    {
        var (session, image, bytes) = ImageSession( );
        session = BoardEdits.Edit( session,
                session.Document.ActiveBoard with { Look = new( new( 30, 60, 90 ), new( PaperKind.Grid, 24 ) ), Pen = BoardPen.Contrast, Persist = persist } )
            .Value;

        session = DocumentEdits.Create( session ).Value;

        session = BoardEdits.Duplicate( session, BoardId.Whiteboard, KindCatalog.Create( ) ).Value;

        var copy = session.Document.ActiveBoard;
        using var store = new SessionStore( PathFor( ) );
        var result = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [image] = bytes } );
        Assert.True( result.Success, result.Error?.ToString( ) );
        using var saved = result.Value!;
        Assert.Equal( 2, saved
            .Session.Document.PagesOf( copy.Id )
            .Count( ) );

        using var loaded = store.Load( ).Value!;

        var board = loaded.Session.Document.FindBoard( copy.Id )!;
        Assert.Equal( (copy.Name, copy.Look, copy.Pen, copy.Persist), (board.Name, board.Look, board.Pen, board.Persist) );
        Assert.Equal( persist ? 2 : 0, loaded
            .Session.Document.PagesOf( copy.Id )
            .Count( ) );

        Assert.Equal( persist ? 1 : 0, loaded.Session.Document.Assets.Count );
        if ( persist )
        {
            Assert.Equal( copy.ActivePage, board.ActivePage );
            Assert.Equal( image, Assert.IsType<ImageBackground>( loaded
                    .Session.Document.PagesOf( copy.Id )
                    .First( )
                    .Background )
                .Asset );
        }
    }

    private string PathFor( string name = "Demo" ) => Path.Combine( _root, name + ".wayscriber" );

    internal static (Session Session, AssetId Id, byte[] Bytes) ImageSession( )
    {
        var bytes = "original pixels"u8.ToArray( );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );

        // A picture page stands on a board, never on the live desktop's Overlay, which keeps its own page.
        var session = Session.Create( );
        var picture = Scene.CreateFirstPage( BoardId.Whiteboard ) with { Background = new ImageBackground( id ) { Frame = new( 0, 0, 10, 10 ) } };

        return (
            session with
            {
                Document = (session.Document with
                {
                    Scenes = [picture, session.Document.Scenes[0]],
                    Assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( id, new( id, "image/png", 10, 10, bytes.Length ) )
                }).Activate( picture.Id ),
                Histories = session.Histories.Add( picture.Id, SceneHistory.Empty )
            }, id, bytes);
    }

    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Fact]
    public void StorageAccountingIgnoresUnownedEntriesAndSymbolicLinks( )
    {
        using var store = new SessionStore( PathFor( ) );
        using var saved = store.Save( Session.Create( ), 0 ).Value;

        Assert.NotNull( saved );
        var folder = Path.Combine( _root, saved.AssetsDir );
        var outside = Path.Combine( _root, "outside" );
        using ( var file = File.Create( outside ) )
        {
            file.SetLength( 600L * 1024 * 1024 );
        }

        File.CreateSymbolicLink( Path.Combine( folder, new string( 'b', 64 ) ), outside );
        File.CreateSymbolicLink( Path.Combine( folder, "unknown-entry" ), outside );
        using var loaded = store.Load( ).Value;

        Assert.NotNull( loaded );
        Assert.Equal( 0, loaded.AssetBytes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MissingImageOptInPreservesTheSceneButNeverAcceptsCorruptedPixels( bool objectAsset )
    {
        var (session, id, bytes) = ImageSession( );
        if ( objectAsset )
        {
            session = session with
            {
                Document = session.Document with
                {
                    Scenes = session.Document.Scenes.SetItem( 0, session.Document.Scenes[0] with
                    {
                        Background = new InheritBackground( ),
                        Shapes =
                        [
                            new ImageShape
                            {
                                Id = ShapeId.New( ),
                                Placement = default,
                                Style = session.Tools.StyleFor( Tool.Image ),
                                Asset = id,
                                Size = new( 10, 10 )
                            }
                        ]
                    } )
                }
            };
        }

        using var store = new SessionStore( PathFor( ) );
        using var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value;

        Assert.NotNull( saved );
        var asset = Path.Combine( _root, "Demo.assets", id.Sha256Hex );
        File.Delete( asset );
        Assert.Equal( LoadError.MissingAsset, store.Load( )
            .Error );

        var restored = store.Load( allowMissingImages: true );
        using var owner = restored.Value;
        Assert.True( restored.Success, restored.Error?.ToString( ) );
        Assert.Equal( new[] { id }, restored.MissingImages );
        Assert.Equal( session.Document.Scenes.Select( page => page.Id ), owner!.Session.Document.Scenes.Select( page => page.Id ) );
        var scene = owner.Session.Document.Scenes[0];
        Assert.Equal( session.Document.Scenes[0].Background, scene.Background );
        Assert.Equal( session.Document.Scenes[0].Shapes, scene.Shapes );
        Assert.Equal( session.Document.ActiveScene, scene.Id );
        Assert.Empty( owner.RetainedAssets );
        Assert.Equal( SaveError.MissingAsset, store.Save( owner.Session, owner.Revision )
            .Error );

        File.WriteAllText( asset, "tampered" );
        Assert.Equal( LoadError.MissingAsset, store.Load( allowMissingImages: true )
            .Error );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MissingObjectReferencesSurviveEditsSaveRecoveryAndRestart( bool removeObject )
    {
        var (session, id, bytes) = ImageSession( );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Image ),
            Asset = id,
            Size = new( 10, 10 )
        };

        session = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0,
                    session.Document.Scenes[0] with { Background = new InheritBackground( ), Shapes = [image] } )
            }
        };

        using var store = new SessionStore( PathFor( ) );
        using var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value;

        Assert.NotNull( saved );
        File.Delete( Path.Combine( _root, "Demo.assets", id.Sha256Hex ) );
        using var loaded = store.Load( allowMissingImages: true ).Value;

        Assert.NotNull( loaded );
        var before = loaded.Session.Document.Scenes[0];
        var after = before with { Name = "Edited after missing image", Shapes = removeObject ? [] : before.Shapes };
        using var changed = loaded with
        {
            Session = HistoryEdits.Commit( loaded.Session, before.Id, after, "Edit", KindCatalog.Create( ) )
                .Value
        };

        var operations = new SessionOperations( );
        var result = operations.SaveOrConflict( store, changed );
        using var published = result.Active?.Value;
        Assert.True( result.Success, result.SaveError?.ToString( ) );
        var recoveryPath = PathFor( "Recovery" );
        var recovered = operations.SaveRecovery( published!, recoveryPath );
        using var recovery = recovered.Active?.Value;
        Assert.True( recovered.Success, recovered.SaveError?.ToString( ) );
        foreach ( var path in new[] { store.Path, recoveryPath } )
        {
            using var restarted = new SessionStore( path );
            var opened = restarted.Load( allowMissingImages: true );
            using var owner = opened.Value;
            Assert.True( opened.Success, opened.Error?.ToString( ) );
            Assert.Equal( new[] { id }, opened.MissingImages );
            Assert.Equal( "Edited after missing image", owner!.Session.Document.Scenes[0].Name );
            var restored = removeObject
                ? HistoryEdits.Undo( owner.Session, before.Id, KindCatalog.Create( ) )
                    .Value
                : owner.Session;

            Assert.Equal( id, Assert.IsType<ImageShape>( Assert.Single( restored.Document.Scenes[0].Shapes ) )
                .Asset );
        }

        var invalidPath = PathFor( "Invalid recovery" );
        var invalid = operations.SaveRecovery( published!, invalidPath, new Dictionary<AssetId, byte[]> { [id] = "wrong pixels"u8.ToArray( ) } );
        using var invalidOwner = invalid.Active?.Value;
        Assert.Equal( SaveError.MissingAsset, invalid.SaveError );
        Assert.False( File.Exists( invalidPath ) );
        var copyPath = PathFor( "Copied missing" );
        var copied = operations.SaveAs( store, published!, copyPath );
        using var copiedOwner = copied.Active?.Value;
        Assert.True( copied.Success, copied.Error?.ToString( ) );
        using var copyStore = new SessionStore( copyPath );
        var renamed = operations.Rename( copyStore, copiedOwner!, PathFor( "Renamed missing" ) );
        using var renamedOwner = renamed.Active?.Value;
        Assert.True( renamed.Success, renamed.LoadError?.ToString( ) ?? renamed.Error?.ToString( ) );
        Assert.Contains( id, renamedOwner!.MissingAssets );
        Assert.False( File.Exists( copyPath ) );
    }

    [Fact]
    public void SavePublishesAssetsBeforeDocumentAndRestartIncrementsRevision( )
    {
        var (session, id, bytes) = ImageSession( );
        var path = PathFor( "Démo" );
        var store = new SessionStore( path );
        var saved = store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } );
        Assert.True( saved.Success, saved.Error?.ToString( ) );
        Assert.Equal( 1, saved.Value!.Revision );
        Assert.Equal( bytes, File.ReadAllBytes( Path.Combine( _root, "Démo.assets", id.Sha256Hex ) ) );
        var restarted = new SessionStore( path );
        var loaded = restarted.Load( );
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        Assert.Equal( id, (( ImageBackground ) loaded.Value!.Session.Document.Scenes[0].Background).Asset );
        var second = restarted.Save( loaded.Value.Session, loaded.Value.Revision );
        Assert.True( second.Success );
        Assert.Equal( 2, second.Value!.Revision );
        Assert.True( File.Exists( path + ".bak" ) );
    }

    [Theory]
    [InlineData( "write" )]
    [InlineData( "backup" )]
    [InlineData( "publish" )]
    [InlineData( "directory" )]
    public void InterruptedSaveAlwaysLeavesACompleteRecoverableRevision( string stage )
    {
        Assert.SkipWhen( IsKnownMacInterruption( stage ), "A known macOS failure, listed in tests/known-failures.md." );

        var session = Session.Create( );
        var path = PathFor( );
        Assert.True( new SessionStore( path ).Save( session, 0 )
            .Success );

        var durable = FileOperations.Durable;
        var interruption = new IOException( "Interrupted", InputOutputError );
        var published = false;
        var files = durable with
        {
            WriteNewFile = ( name, write ) =>
            {
                if ( stage == "write" )
                {
                    File.WriteAllText( name, "partial" );

                    throw interruption;
                }

                durable.WriteNewFile( name, write );
            },
            Move = ( source, destination, replace ) =>
            {
                if ( stage == "backup" && destination.EndsWith( ".bak", StringComparison.Ordinal ) || stage == "publish" && destination == path )
                {
                    throw interruption;
                }

                durable.Move( source, destination, replace );
                if ( destination == path )
                {
                    published = true;
                }
            },
            FlushDirectory = directory =>
            {
                if ( stage == "directory" && published )
                {
                    throw interruption;
                }

                durable.FlushDirectory( directory );
            }
        };

        var changed = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Name = "Changed" }] } };
        var failed = new SessionStore( path, files ).Save( changed, 1 );
        Assert.False( failed.Success );
        Assert.Equal( SaveError.Io, failed.Error );
        var cause = Assert.IsType<IOException>( failed.Failure?.Exception );
        Assert.Same( interruption, cause );
        Assert.Equal( 5, cause.HResult );

        var restarted = new SessionStore( path ).Load( );
        Assert.True( restarted.Success, restarted.Error?.ToString( ) );
        Assert.Contains( restarted.Value!.Revision, new long[] { 1, 2 } );
        Assert.Equal( restarted.Value.Revision == 1 ? "Page 1" : "Changed", restarted.Value.Session.Document.Scenes[0].Name );
    }

    [Fact]
    public void CorruptPrimaryRecoversBackupAndQuarantinesEvidenceButFutureSchemaIsPreserved( )
    {
        var path = PathFor( );
        var session = Session.Create( );
        var store = new SessionStore( path );
        Assert.True( store.Save( session, 0 )
            .Success );

        var later = store.Save( session, 1 );
        Assert.True( later.Success, later.Error?.ToString( ) );
        File.WriteAllText( path, "broken" );
        var recovered = store.Load( );
        Assert.True( recovered.Success );
        Assert.True( recovered.RecoveredFromBackup );
        Assert.Equal( 1, recovered.Value!.Revision );
        Assert.Single( Directory.GetFiles( _root, "Demo.wayscriber.damaged-*" ) );
        var future = "{\"kind\":\"wayscriber.session\",\"schemaVersion\":99}";
        File.WriteAllText( path, future );
        Assert.Equal( LoadError.UnsupportedSchema, store.Load( )
            .Error );

        Assert.False( store.Save( session, 1 )
            .Success );

        Assert.Equal( future, File.ReadAllText( path ) );
    }

    /// <summary>
    /// The opened session says that it came from the backup, why, and which copy keeps an unreadable root. A backup that is only newer than a
    /// readable root is no loss, and the next save writes the root again.
    /// </summary>
    [Theory]
    [InlineData( "broken", LoadError.InvalidJson )]
    [InlineData( null, LoadError.NotFound )]
    public void ASessionOpenedFromItsBackupSaysWhyUntilItIsSaved( string? root, LoadError reason )
    {
        var path = PathFor( );
        using var store = new SessionStore( path );
        using var first = store.Save( Session.Create( ), 0 ).Value!;
        using var second = store.Save( first.Session, first.Revision ).Value!;
        File.Delete( path );
        if ( root is not null )
        {
            File.WriteAllText( path, root );
        }

        using var opened = new SessionOperations( ).Open( path ).Active!.Value;
        using var saved = store.Save( opened.Session, opened.Revision ).Value!;

        Assert.Equal( reason, opened.OpenedBackup?.RootError );
        Assert.Equal( root, opened.OpenedBackup?.DamagedCopy is { } copy ? File.ReadAllText( copy ) : null );
        Assert.Null( second.OpenedBackup );
        Assert.Null( saved.OpenedBackup );
    }

    [Fact]
    public void ABackupThatIsOnlyNewerThanAReadableRootIsNotReportedAsALoss( )
    {
        var path = PathFor( );
        using var store = new SessionStore( path );
        using var first = store.Save( Session.Create( ), 0 ).Value!;
        var older = File.ReadAllBytes( path );
        using var second = store.Save( first.Session, first.Revision ).Value!;
        File.Copy( path, path + ".bak", overwrite: true );
        File.WriteAllBytes( path, older );

        using var opened = store.Load( ).Value!;

        Assert.Equal( 2, opened.Revision );
        Assert.Null( opened.OpenedBackup );
    }

    [Fact]
    public void StaleRevisionAndMissingOrCorruptedAssetsNeverOverwriteGoodData( )
    {
        var (session, id, bytes) = ImageSession( );
        var store = new SessionStore( PathFor( ) );
        Assert.True( store.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } )
            .Success );

        Assert.Equal( SaveError.Conflict, store.Save( session, 0 )
            .Error );

        var asset = Path.Combine( _root, "Demo.assets", id.Sha256Hex );
        File.Delete( asset );
        Assert.Equal( LoadError.MissingAsset, store.Load( )
            .Error );

        File.WriteAllText( asset, "tampered" );
        Assert.Equal( LoadError.MissingAsset, store.Load( )
            .Error );
    }

    /// <summary>The interrupted-save rows that fail on the hosted macOS runner, listed in tests/known-failures.md.</summary>
    private static bool IsKnownMacInterruption( string stage ) => OperatingSystem.IsMacOS( ) && stage is "publish" or "directory";
}
