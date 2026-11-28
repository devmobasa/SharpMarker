using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class CatalogueReceiptTests
{
    [Fact]
    public void AnUnusedReceiptIsSupersededByANewerEntryAndItsRemoval( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-catalogue-receipt-" );
        try
        {
            var catalogue = new SessionCatalogue( Path.Combine( root.FullName, "sessions.json" ) );
            var entry = new CatalogueEntry( Guid.NewGuid( ), "Original", Path.Combine( root.FullName, "drawing.wayscriber" ),
                DateTimeOffset.UnixEpoch, null, null );
            Assert.True( catalogue.Record( entry ).Success );
            var old = Assert.IsType<CatalogueRemoval>( catalogue.Remove( entry.Path ).Removed );
            var newer = entry with { DisplayName = "New label", LastOpenedUtc = DateTimeOffset.UnixEpoch.AddDays( 1 ) };
            Assert.True( catalogue.Record( newer ).Success );
            var recent = Assert.IsType<CatalogueRemoval>( catalogue.Remove( entry.Path ).Removed );

            var ignored = catalogue.Restore( old );
            Assert.True( ignored.Success );
            Assert.False( ignored.Changed );
            Assert.Empty( ignored.Entries );
            Assert.Equal( newer, Assert.Single( catalogue.Restore( recent ).Entries ).Entry );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AConsumedReceiptCannotReverseALaterForgetEvenAcrossCatalogueInstances( bool rename )
    {
        var root = Directory.CreateTempSubdirectory( "sm-catalogue-receipt-" );
        try
        {
            var path = Path.Combine( root.FullName, "sessions.json" );
            var catalogue = new SessionCatalogue( path );
            var entry = new CatalogueEntry( Guid.NewGuid( ), "Original", Path.Combine( root.FullName, "drawing.wayscriber" ),
                DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddHours( 1 ), null );
            Assert.True( catalogue.Record( entry ).Success );
            var first = Assert.IsType<CatalogueRemoval>( catalogue.Remove( entry.Path ).Removed );
            Assert.True( catalogue.Restore( first ).Success );
            var afterRestore = File.ReadAllBytes( path );
            Assert.True( catalogue.Restore( first ).Success );
            Assert.Equal( afterRestore, File.ReadAllBytes( path ) );
            if ( rename )
            {
                Assert.True( catalogue.RenameDisplayName( entry.Path, "New label" ).Success );
            }

            var later = Assert.IsType<CatalogueRemoval>( catalogue.Remove( entry.Path ).Removed );
            var stale = new SessionCatalogue( path ).Restore( first );
            Assert.True( stale.Success );
            Assert.Empty( stale.Entries );
            Assert.True( catalogue.Restore( later ).Success );
            var expected = rename ? "New label" : "Original";
            Assert.Equal( expected, Assert.Single( catalogue.Load( ).Entries ).Entry.DisplayName );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
