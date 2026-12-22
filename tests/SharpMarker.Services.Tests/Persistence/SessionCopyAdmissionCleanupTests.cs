using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[Collection( "Asset descriptor capacity" )]
public sealed class SessionCopyAdmissionCleanupTests
{
    [Fact]
    public void LoadingAReusedFullStoreKeepsEveryReachableAssetOwned( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-reused-full-" ).FullName;

        try
        {
            var (session, bytes) = AssetDescriptorLifetimeTests.Images( SessionStore.MaximumRetainedAssets );
            using var store = new SessionStore( Path.Combine( root, "Full.wayscriber" ) );
            var first = store.Save( session, 0, bytes );
            Assert.True( first.Success, $"Save {store.Path}: {first.Error}; HResult={first.Failure?.Exception.HResult}; {first.Failure?.Exception}" );
            using var saved = first.Value!;

            for ( var attempt = 0; attempt < 3; attempt++ )
            {
                var read = store.Load( );
                Assert.True( read.Success, $"Load {store.Path}: {read.Error}; HResult={read.Failure?.Exception.HResult}; {read.Failure?.Exception}" );
                using var loaded = read.Value!;

                Assert.Equal( bytes.Keys.ToHashSet( ), loaded.RetainedAssets.Keys.ToHashSet( ) );
                var result = store.Save( loaded.Session, loaded.Revision );
                using var resaved = result.Value;
                Assert.True( result.Success, $"Save {store.Path}: {result.Error}; HResult={result.Failure?.Exception.HResult}; {result.Failure?.Exception}" );
            }
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CopyExceptionBeforeSaveResultRemovesAdmissionAndOwnedStaging( bool clockFault )
    {
        var root = Directory.CreateTempSubdirectory( "sm-copy-exception-" ).FullName;

        try
        {
            using var source = new SessionStore( Path.Combine( root, "Source.wayscriber" ) );
            using var saved = source.Save( SharpMarker.Domain.Session.Create( ), 0 ).Value!;

            var destination = Path.Combine( root, "Copy.wayscriber" );
            var durable = FileOperations.Durable;
            var files = durable with
            {
                WriteNewFile = ( path, write ) =>
                {
                    if ( Path
                        .GetFileName( path )
                        .StartsWith( "Copy.wayscriber.tmp-", StringComparison.Ordinal ) )
                    {
                        throw new ArgumentException( "write admission failed before SaveResult" );
                    }

                    durable.WriteNewFile( path, write );
                }
            };

            var clock = new ManualTimeProvider( systemTime: new( ) );
            clock.OnUtcNow = static ( ) =>
            {
                throw new ArgumentException( "metadata clock failed after copy admission" );
            };

            Assert.False( new SessionOperations( files, clockFault ? clock : null ).SaveAs( source, saved, destination )
                .Success );

            Assert.False( File.Exists( destination + ".copy" ) );
            Assert.False( Directory.Exists( Path.Combine( root, "Copy.assets" ) ) );
            var retry = new SessionOperations( ).SaveAs( source, saved, destination );
            Assert.True( retry.Success, retry.Error.ToString( ) );
            retry.Active!.Value.Dispose( );
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void CleanupPathFailureDoesNotReplaceTheOriginalIoResult( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-cleanup-path-" ).FullName;

        try
        {
            using var source = new SessionStore( Path.Combine( root, "Source.wayscriber" ) );
            using var saved = source.Save( SharpMarker.Domain.Session.Create( ), 0 ).Value!;

            var parent = Directory.CreateDirectory( Path.Combine( root, "destination" ) ).FullName;

            var clock = new ManualTimeProvider( systemTime: new( ) );
            clock.OnUtcNow = ( ) =>
            {
                Directory.Move( parent, parent + "-owned" );
                Directory.CreateSymbolicLink( parent, parent );

                throw new IOException( "Destination path became unavailable after admission." );
            };

            var result = new SessionOperations( time: clock ).SaveAs( source, saved, Path.Combine( parent, "Copy.wayscriber" ) );
            Assert.Equal( SessionOperationError.Io, result.Error );
            var reopened = source.Load( );
            using var retained = reopened.Value;
            Assert.True( reopened.Success );
            File.Delete( parent );
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }
}
