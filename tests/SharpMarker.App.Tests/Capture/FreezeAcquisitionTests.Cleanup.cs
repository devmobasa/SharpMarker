namespace SharpMarker.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Fact]
    public void ASetupFailureRemovesTheFreezeFixturesTemporaryDirectory( )
    {
        FreezeFixture? created = null;
        var failure = new InvalidOperationException( nameof( ASetupFailureRemovesTheFreezeFixturesTemporaryDirectory ) );
        try
        {
            var error = Assert.Throws<InvalidOperationException>( ( ) => new FreezeFixture( unseen: fixture =>
            {
                created = fixture;

                throw failure;
            } ) );

            Assert.Same( failure, error );
            Assert.NotNull( created );
            Assert.False( Directory.Exists( created.RootPath ) );
        }
        finally
        {
            // The regression also owns cleanup when it runs against the leaking fixture.
            if ( Directory.Exists( created?.RootPath ) )
            {
                created!.Dispose( );
            }
        }
    }
}
