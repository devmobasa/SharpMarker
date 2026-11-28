using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

/// <summary>Session roots, the style library and small journals refuse an oversized file with a typed error and keep it.</summary>
public sealed class StorageLimitTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-storage-limits-" ).FullName;

    [Fact]
    public void AnOversizedSessionRootIsRefusedTypedAndKeptInPlace( )
    {
        var path = Path.Combine( _root, "Large.wayscriber" );
        Sparse( path, StorageLimits.SessionRootBytes + 1 );
        using var store = new SessionStore( path );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var loaded = store.Load( );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( LoadError.TooLarge, loaded.Error );
        Assert.InRange( allocated, 0, StorageLimits.SessionRootBytes - 1 );
        Assert.Equal( StorageLimits.SessionRootBytes + 1, new FileInfo( path ).Length );
        Assert.Equal( SaveError.InvalidExisting, store.Save( Session.Create( ), 0 )
            .Error );

        Assert.Equal( StorageLimits.SessionRootBytes + 1, new FileInfo( path ).Length );
    }

    [Fact]
    public void BackupRecoveryStillWorksAfterAnOversizedPrimary( )
    {
        var path = Path.Combine( _root, "Recovered.wayscriber" );
        using ( var writer = new SessionStore( path ) )
        {
            using var first = writer.Save( Session.Create( "Recovered" ), 0 ).Value!;

            using var second = writer.Save( first.Session, first.Revision ).Value!;
        }

        File.Delete( path );
        Sparse( path, StorageLimits.SessionRootBytes + 1 );
        using var store = new SessionStore( path );

        var loaded = store.Load( );

        Assert.True( loaded.Success, loaded.Error.ToString( ) );
        Assert.True( loaded.RecoveredFromBackup );
        Assert.Equal( 1, loaded.Value!.Revision );

        // The oversized primary is set aside whole, not overwritten, so its bytes remain for recovery.
        var damaged = Assert.Single( Directory.GetFiles( _root, "Recovered.wayscriber.damaged-*" ) );
        Assert.Equal( StorageLimits.SessionRootBytes + 1, new FileInfo( damaged ).Length );
        using var saved = store.Save( loaded.Value.Session, loaded.Value.Revision ).Value;

        Assert.Equal( 2, saved?.Revision );
        loaded.Value.Dispose( );
    }

    [Fact]
    public void ATenThousandStrokeSessionFillsAtMostAThirdOfTheRootLimit( )
    {
        var session = TenThousandStrokes( );

        var bytes = SessionCodec.Encode( session, 1, "Measured.assets", DateTimeOffset.UnixEpoch );

        TestContext.Current.TestOutputHelper!.WriteLine( $"10,000-stroke session root: {bytes.Length} bytes" );
        Assert.InRange( 3L * bytes.Length, 0, StorageLimits.SessionRootBytes );
    }

    [Fact]
    public void AnOversizedCopyRecordRefusesTheCopyAndIsKept( )
    {
        var path = Path.Combine( _root, "Copied.wayscriber" );
        Sparse( path + ".copy", StorageLimits.JournalBytes + 1 );

        var created = new SessionOperations( ).Create( path );

        Assert.Null( created.Active );
        Assert.Equal( SessionOperationError.Io, created.Error );
        Assert.False( File.Exists( path ) );
        Assert.Equal( StorageLimits.JournalBytes + 1, new FileInfo( path + ".copy" ).Length );
    }

    [Fact]
    public void AnOversizedStyleLibraryIsRefusedTypedAndKept( )
    {
        var path = Path.Combine( _root, "styles.json" );
        Sparse( path, StorageLimits.StyleLibraryBytes + 1 );
        var store = new StyleLibraryStore( path );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var loaded = store.Load( );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( SettingsError.TooLarge, loaded.Error );
        Assert.Equal( StyleLibrary.BuiltIns.Presets.Length, loaded.Value!.Presets.Length );
        Assert.InRange( allocated, 0, StorageLimits.StyleLibraryBytes - 1 );
        Assert.Equal( SettingsError.TooLarge, store.Save( StyleLibrary.BuiltIns )
            .Error );

        Assert.Equal( StorageLimits.StyleLibraryBytes + 1, new FileInfo( path ).Length );
    }

    [Fact]
    public void AStyleLibraryAtItsLimitLoads( )
    {
        var path = Path.Combine( _root, "styles.json" );
        Assert.True( new StyleLibraryStore( path ).Save( StyleLibrary.BuiltIns )
            .Success );

        PadTo( path, StorageLimits.StyleLibraryBytes );

        var loaded = new StyleLibraryStore( path ).Load( );

        Assert.Null( loaded.Error );
        Assert.Equal( StyleLibrary.BuiltIns.Presets.Length, loaded.Value!.Presets.Length );
    }

    [Fact]
    public void AnOversizedRecentListIsSetAsideWholeAndRestarted( )
    {
        var path = Path.Combine( _root, "sessions.json" );
        Sparse( path, StorageLimits.JournalBytes + 1 );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var loaded = new SessionCatalogue( path ).Load( );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.True( loaded.Success );
        Assert.True( loaded.RecoveredFromDamage );
        Assert.Empty( loaded.Entries );
        Assert.InRange( allocated, 0, StorageLimits.JournalBytes - 1 );
        var damaged = Assert.Single( Directory.GetFiles( _root, "sessions.json.damaged-*" ) );
        Assert.Equal( StorageLimits.JournalBytes + 1, new FileInfo( damaged ).Length );
    }

    [Fact]
    public void ARecentListAtItsLimitLoads( )
    {
        var path = Path.Combine( _root, "sessions.json" );
        var session = Path.Combine( _root, "Listed.wayscriber" );
        var catalogue = new SessionCatalogue( path );
        Assert.True( catalogue.Record( new( Guid.NewGuid( ), "Listed", session, DateTimeOffset.UnixEpoch, null, null ) )
            .Success );

        PadTo( path, StorageLimits.JournalBytes );

        var loaded = new SessionCatalogue( path ).Load( );

        Assert.True( loaded.Success );
        Assert.False( loaded.RecoveredFromDamage );
        Assert.Equal( session, Assert.Single( loaded.Entries )
            .Entry.Path );
    }

    internal static Session TenThousandStrokes( )
    {
        var kinds = KindCatalog.Create( );
        var session = Session.Create( "Measured" );
        var scene = session.Document.Scenes[0];
        var style = session.Tools.StyleFor( Tool.Pen );
        var strokes = Enumerable
            .Range( 0, 10_000 )
            .Select( index => Stroke( index, style ) )
            .ToArray( );

        // The last fifty strokes are undoable draws, the persisted history depth.
        const int Drawn = 50;
        session = session with { Document = session.Document with { Scenes = [scene with { Shapes = [.. strokes[..^Drawn]] }] } };
        foreach ( var stroke in strokes[^Drawn..] )
        {
            var current = session.Document.Scenes[0];
            var drawn = current with { Shapes = current.Shapes.Add( stroke ) };
            session = HistoryEdits.Commit( session, current.Id, drawn, "Draw", kinds ).Value;
        }

        return session;
    }

    /// <summary>A freehand stroke of 100 smoothed points with pressure, fractional like a simplified pointer path.</summary>
    private static StrokeShape Stroke( int index, Style style )
    {
        var points = ImmutableArray.CreateBuilder<Point2>( 100 );
        var pressure = ImmutableArray.CreateBuilder<float>( 100 );
        for ( var point = 0; point < 100; point++ )
        {
            var phase = point * 0.21f + index * 0.37f;
            points.Add( new( point * 1.37f + MathF.Sin( phase ) * 2.13f, MathF.Sin( phase * 0.5f ) * 7.31f ) );
            pressure.Add( 0.35f + 0.5f * MathF.Abs( MathF.Sin( phase * 0.3f ) ) );
        }

        return new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 40.5f + index % 100 * 18.25f, 60.75f + index / 100 * 9.5f ), 0 ),
            Style = style,
            Points = points.MoveToImmutable( ),
            Pressure = pressure.MoveToImmutable( )
        };
    }

    internal static void Sparse( string path, long length )
    {
        using var stream = new FileStream( path, FileMode.CreateNew, FileAccess.Write );
        stream.SetLength( length );
    }

    internal static void PadTo( string path, long length )
    {
        var current = new FileInfo( path ).Length;
        Assert.InRange( current, 0, length );
        using var stream = new FileStream( path, FileMode.Append, FileAccess.Write );
        var spaces = new byte[64 * 1024];
        spaces
            .AsSpan( )
            .Fill( ( byte ) ' ' );

        while ( current < length )
        {
            var count = ( int ) Math.Min( spaces.Length, length - current );
            stream.Write( spaces, 0, count );
            current += count;
        }
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
