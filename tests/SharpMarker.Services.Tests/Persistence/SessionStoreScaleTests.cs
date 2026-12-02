using System.Security.Cryptography;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>A save costs what changed: it finds the session's images without validating it, and walks the session once.</summary>
public sealed class SessionStoreScaleTests : IDisposable
{
    private const int Shapes = 300;

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sm-session-scale-" );

    [Fact]
    public void SavesAndLoadsFindImagesWithoutInspectingAShape( )
    {
        var kinds = KindCatalog.Create( );
        var (session, images) = LongSession( kinds );
        var counting = new CountingKinds( );
        using var store = new SessionStore( Path.Combine( _directory.FullName, "Long.wayscriber" ), static bytes => SessionCodec.Decode( bytes ),
            kinds: counting.Registry );

        using var first = store.Save( session, 0, images ).Value;
        Assert.NotNull( first );
        var edited = LargeSessions.Commit( session, session.Document.Scenes[0].Id, LargeSessions.Stroke( 9_000 ), kinds );
        using var second = store.Save( edited, first.Revision ).Value;
        Assert.NotNull( second );
        var loaded = store.Load( );
        using var opened = loaded.Value;

        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        Assert.Equal( 0, counting.Inspections );
    }

    [Fact]
    public void AnAutosaveDecodesNothingCopiesNothingAndFlushesEachDirectoryOnce( )
    {
        var kinds = KindCatalog.Create( );
        var (session, images) = LongSession( kinds );
        var path = Path.Combine( _directory.FullName, "Autosaved.wayscriber" );
        var revision = SaveTwice( path, session, images );
        var counting = new CountingKinds( );
        var codec = new CountingCodec( );
        var files = new CountingFiles( );
        using var store = new SessionStore( path, codec.Decode, files.Operations, counting.Registry );

        long written = 0;
        for ( var save = 0; save < 3; save++ )
        {
            if ( save == 1 )
            {
                counting.Reset( );
            }

            var previous = File.ReadAllBytes( path );
            session = LargeSessions.Commit( session, session.Document.Scenes[0].Id, LargeSessions.Stroke( 9_000 + save ), kinds );
            using var saved = store.Save( session, revision ).Value;
            Assert.NotNull( saved );
            revision = saved.Revision;
            written += new FileInfo( path ).Length;
            Assert.Equal( previous, File.ReadAllBytes( path + ".bak" ) );
        }

        Assert.Equal( 0, codec.Decodes );
        Assert.Equal( 3, files.Writes );
        Assert.Equal( written, files.WrittenBytes );
        Assert.Equal( 3, files.Flushed.Count( name => name == _directory.Name ) );
        Assert.Equal( 3, files.Flushed.Count( name => name == "Autosaved.assets" ) );
        Assert.Equal( 6, files.Flushed.Count );
        Assert.Equal( 3, files.Links );
        Assert.True( counting.AssetLookups <= 2 * (Shapes + 60), $"{counting.AssetLookups} image lookups for two saves of one edited page" );
    }

    [Fact]
    public void ARootAnotherWriterChangedIsDecodedAgain( )
    {
        var kinds = KindCatalog.Create( );
        var (session, images) = LongSession( kinds );
        var path = Path.Combine( _directory.FullName, "Changed.wayscriber" );
        var revision = SaveTwice( path, session, images );
        File.WriteAllBytes( path + ".other", File.ReadAllBytes( path ) );
        File.Move( path + ".other", path, true );
        var codec = new CountingCodec( );
        using var store = new SessionStore( path, codec.Decode );

        using var saved = store.Save( session, revision ).Value;

        Assert.NotNull( saved );
        Assert.Equal( 1, codec.Decodes );
    }

    [Fact]
    public void WithoutLinksTheBackupIsACopyOfTheReplacedRoot( )
    {
        var kinds = KindCatalog.Create( );
        var (session, images) = LongSession( kinds );
        var path = Path.Combine( _directory.FullName, "Copied.wayscriber" );
        var revision = SaveTwice( path, session, images );
        var previous = File.ReadAllBytes( path );
        var files = new CountingFiles( links: false );
        using var store = new SessionStore( path, files.Operations );

        using var saved = store.Save( session with { Info = session.Info with { Name = "Copied" } }, revision ).Value;

        Assert.NotNull( saved );
        Assert.Equal( previous, File.ReadAllBytes( path + ".bak" ) );
        Assert.Equal( 2, files.Writes );
        Assert.Equal( ["Copied.assets", _directory.Name], files.Flushed );
        Assert.NotEqual( NativeFiles.Identity( path )?.Inode, NativeFiles.Identity( path + ".bak" )?.Inode );
    }

    [Theory]
    [InlineData( "link" )]
    [InlineData( "backup" )]
    [InlineData( "publish" )]
    [InlineData( "flush" )]
    public void AnInterruptedLinkedBackupLeavesACompleteRevision( string stage )
    {
        Assert.SkipWhen( IsKnownMacLinkedInterruption( stage ), "A known macOS failure, listed in tests/known-failures.md." );

        var kinds = KindCatalog.Create( );
        var (session, images) = LongSession( kinds );
        var path = Path.Combine( _directory.FullName, "Interrupted.wayscriber" );
        var revision = SaveTwice( path, session, images );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Link = ( source, destination ) =>
            {
                if ( stage == "link" )
                {
                    throw new IOException( "Interrupted" );
                }

                return durable.Link( source, destination );
            },
            Move = ( source, destination, replace ) =>
            {
                if ( stage == "backup" && destination == path + ".bak" || stage == "publish" && destination == path )
                {
                    throw new IOException( "Interrupted" );
                }

                durable.Move( source, destination, replace );
            },
            FlushDirectory = directory =>
            {
                // The image folder is flushed before publication; only the session directory's flush after it is interrupted.
                if ( Path.GetFileName( directory ) != "Interrupted.assets" )
                {
                    throw new IOException( stage == "flush" ? "Interrupted" : "Unexpected flush before publication" );
                }

                durable.FlushDirectory( directory );
            }
        };

        var changed = session with { Info = session.Info with { Name = "Changed" } };
        Assert.False( new SessionStore( path, files ).Save( changed, revision )
            .Success );

        using var restarted = new SessionStore( path ).Load( ).Value;
        Assert.NotNull( restarted );
        Assert.Equal( stage == "flush" ? revision + 1 : revision, restarted.Revision );
        Assert.Empty( Directory.GetFiles( _directory.FullName, "Interrupted.wayscriber.tmp-*" ) );
    }

    [Fact]
    public void AnImageFolderFlushThatFailedIsPaidBeforeTheRetryPublishesItsRoot( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var images = new Dictionary<AssetId, byte[]> { [id] = bytes };
        var path = Path.Combine( _directory.FullName, "Flushed.wayscriber" );
        var asset = Path.Combine( _directory.FullName, "Flushed.assets", id.Sha256Hex );
        var durable = FileOperations.Durable;
        var failing = durable with
        {
            FlushDirectory = directory =>
            {
                if ( Path.GetFileName( directory ) == "Flushed.assets" && File.Exists( asset ) )
                {
                    throw new IOException( "Interrupted" );
                }

                durable.FlushDirectory( directory );
            }
        };

        using ( var interrupted = new SessionStore( path, failing ) )
        {
            Assert.Equal( SaveError.Io, interrupted.Save( session, 0, images ).Error );
        }

        Assert.True( File.Exists( asset ) );
        Assert.False( File.Exists( path ) );

        var order = new List<string>( );
        var recording = durable with
        {
            FlushDirectory = directory =>
            {
                order.Add( "flush " + Path.GetFileName( directory ) );
                durable.FlushDirectory( directory );
            },
            Move = ( source, destination, replace ) =>
            {
                order.Add( "move " + Path.GetFileName( destination ) );
                durable.Move( source, destination, replace );
            }
        };

        using var retry = new SessionStore( path, recording );
        using var saved = retry.Save( session, 0, images ).Value;

        Assert.NotNull( saved );
        Assert.Contains( "flush Flushed.assets", order );
        Assert.True( order.IndexOf( "flush Flushed.assets" ) < order.IndexOf( "move Flushed.wayscriber" ), string.Join( ", ", order ) );
    }

    [Fact]
    public void AnImageAnotherWriterNamedWithoutAFlushIsFlushedBeforeTheRootThatNeedsIt( )
    {
        var (session, id, bytes) = SessionStoreTests.ImageSession( );
        var path = Path.Combine( _directory.FullName, "Shared.wayscriber" );
        using ( var first = new SessionStore( path ) )
        {
            using var saved = first.Save( session, 0, new Dictionary<AssetId, byte[]> { [id] = bytes } ).Value;
            Assert.NotNull( saved );
        }

        // Another process names an image in the folder, which this process already flushed, and stops before its own flush.
        var other = "other pixels"u8.ToArray( );
        var otherId = new AssetId( Convert.ToHexStringLower( SHA256.HashData( other ) ) );
        File.WriteAllBytes( Path.Combine( _directory.FullName, "Shared.assets", otherId.Sha256Hex ), other );
        var page = session.Document.Scenes[0];
        var both = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.SetItem( 0, page with { Shapes = [LargeSessions.Image( otherId )] } ),
                Assets = session.Document.Assets.SetItem( otherId, new( otherId, "image/png", 10, 10, other.Length ) )
            }
        };

        var order = new List<string>( );
        var durable = FileOperations.Durable;
        var recording = durable with
        {
            FlushDirectory = directory =>
            {
                order.Add( "flush " + Path.GetFileName( directory ) );
                durable.FlushDirectory( directory );
            },
            Move = ( source, destination, replace ) =>
            {
                order.Add( "move " + Path.GetFileName( destination ) );
                durable.Move( source, destination, replace );
            }
        };

        using var second = new SessionStore( path, recording );
        using var published = second.Save( both, 1 ).Value;

        Assert.NotNull( published );
        Assert.Contains( "flush Shared.assets", order );
        Assert.True( order.IndexOf( "flush Shared.assets" ) < order.IndexOf( "move Shared.wayscriber" ), string.Join( ", ", order ) );
    }

    [Fact]
    public void ASaveWithinAMinuteOfTheRecordedOneLeavesTheRecentListUnwritten( )
    {
        var files = new CountingFiles( );
        var catalogue = new SessionCatalogue( Path.Combine( _directory.FullName, "sessions.json" ), files.Operations );
        var saved = DateTimeOffset.UnixEpoch.AddDays( 20_000 );
        var entry = new CatalogueEntry( Guid.NewGuid( ), "Drawing", Path.Combine( _directory.FullName, "Drawing.wayscriber" ), saved, null, saved );

        Assert.True( catalogue.Record( entry ).Success );
        Assert.True( catalogue.Record( entry with { LastSavedUtc = saved.AddSeconds( 30 ) } ).Success );
        Assert.Equal( 1, files.Writes );
        Assert.Equal( saved, Assert.Single( catalogue.Load( ).Entries ).Entry.LastSavedUtc );

        Assert.True( catalogue.Record( entry with { LastSavedUtc = saved.AddMinutes( 2 ) } ).Success );
        Assert.Equal( 2, files.Writes );
        Assert.Equal( saved.AddMinutes( 2 ), Assert.Single( catalogue.Load( ).Entries ).Entry.LastSavedUtc );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TheSavedSessionsListReadsEachRootsEnvelopeNotTheWholeRoot( )
    {
        var kinds = KindCatalog.Create( );
        var (session, images) = LongSession( kinds );
        var catalogue = Path.Combine( _directory.FullName, "sessions.json" );
        long roots = 0;
        for ( var index = 0; index < 3; index++ )
        {
            var path = Path.Combine( _directory.FullName, "Listed " + index + ".wayscriber" );
            var named = session with { Info = session.Info with { Id = Guid.NewGuid( ), Name = "Listed " + index } };
            SaveTwice( path, named, images );
            roots += new FileInfo( path ).Length + new FileInfo( path + ".bak" ).Length;
            Assert.True( new SessionCatalogue( catalogue ).Record( new( named.Info.Id, named.Info.Name, path, named.Info.CreatedUtc, null, null ) ).Success );
        }

        var library = new SessionLibrary( catalogue );
        Assert.Equal( 3, library.Load( ).Items.Length );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var listed = library.Load( );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.All( listed.Items, item => Assert.True( item.Artifacts is { Primary: true, Backup: true, Images: true } ) );
        Assert.True( allocated < roots / 4, $"{allocated} bytes to list {roots} bytes of roots" );
    }

    /// <summary>Saves the session twice, so the path has a root and a backup, and returns the revision the next save expects.</summary>
    private static long SaveTwice( string path, Session session, Dictionary<AssetId, byte[]> images )
    {
        using var store = new SessionStore( path );
        using var first = store.Save( session, 0, images ).Value;
        Assert.NotNull( first );
        using var second = store.Save( session with { Info = session.Info with { Name = "Second" } }, first.Revision ).Value;
        Assert.NotNull( second );

        return second.Revision;
    }

    /// <summary>
    /// Four pages of <see cref="Shapes"/> strokes, each given a real image and then 40 more strokes, so every image is in the pages and in
    /// many history steps; with the bytes each image needs to be saved.
    /// </summary>
    internal static (Session Session, Dictionary<AssetId, byte[]> Images) LongSession( ShapeKindRegistry kinds )
    {
        var session = LargeSessions.Build( kinds, pages: 4, shapes: Shapes, steps: 0 );
        var images = new Dictionary<AssetId, byte[]>( );
        foreach ( var page in session.Document.Scenes.Where( scene => scene.Board == BoardId.Whiteboard ).ToArray( ) )
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes( "pixels of " + page.Name );
            var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );
            images[id] = bytes;
            var info = new AssetInfo( id, "image/png", 10, 10, bytes.Length );
            session = session with { Document = session.Document with { Assets = session.Document.Assets.SetItem( id, info ) } };
            session = LargeSessions.Commit( session, page.Id, LargeSessions.Image( id ), kinds );
            for ( var step = 0; step < 40; step++ )
            {
                session = LargeSessions.Commit( session, page.Id, LargeSessions.Stroke( Shapes + step ), kinds );
            }
        }

        return (session, images);
    }

    private sealed class CountingCodec
    {
        internal int Decodes { get; private set; }

        internal LoadResult Decode( byte[] bytes )
        {
            Decodes++;

            return SessionCodec.Decode( bytes );
        }
    }

    /// <summary>The durable file operations, counting new files and their bytes, directory flushes and links; links can be refused.</summary>
    private sealed class CountingFiles
    {
        internal CountingFiles( bool links = true )
        {
            var durable = FileOperations.Durable;
            Operations = durable with
            {
                WriteNewFile = ( path, write ) =>
                {
                    durable.WriteNewFile( path, write );
                    Writes++;
                    WrittenBytes += new FileInfo( path ).Length;
                },
                FlushDirectory = path =>
                {
                    Flushed.Add( Path.GetFileName( path ) );
                    durable.FlushDirectory( path );
                },
                Link = ( source, destination ) =>
                {
                    Links++;

                    return links && durable.Link( source, destination );
                }
            };
        }

        internal FileOperations Operations { get; }

        internal int Writes { get; private set; }

        internal long WrittenBytes { get; private set; }

        /// <summary>The name of each directory flushed, in order.</summary>
        internal List<string> Flushed { get; } = [];

        internal int Links { get; private set; }
    }

    public void Dispose( ) => _directory.Delete( true );

    /// <summary>The interrupted linked-backup rows that fail on the hosted macOS runner, listed in tests/known-failures.md.</summary>
    private static bool IsKnownMacLinkedInterruption( string stage ) => OperatingSystem.IsMacOS( ) && stage is "backup" or "publish";
}
