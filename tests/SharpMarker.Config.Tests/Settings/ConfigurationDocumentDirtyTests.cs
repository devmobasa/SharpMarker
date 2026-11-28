namespace SharpMarker.Config.Tests;

public sealed class ConfigurationDocumentDirtyTests
{
    private static AppConfig Thickness( AppConfig config, float value ) => config with { Drawing = config.Drawing with { DefaultThickness = value } };

    private static async Task WithDocument( Func<ConfigurationDocument, ConfigurationStore, Task> body )
    {
        var root = Directory.CreateTempSubdirectory( "sm-dirty-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var selected = Path.Combine( root.FullName, "selected.json" );
            var store = new ConfigurationStore( paths, selected );
            var document = new ConfigurationDocument( store );
            await document.LoadAsync( );
            await body( document, store );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task UndoingAnEditByHandMakesTheDocumentCleanAgain( )
    {
        await WithDocument( ( document, _ ) =>
        {
            var original = document.Config.Drawing.DefaultThickness;
            Assert.False( document.Dirty );

            document.Update( config => Thickness( config, original + 3 ) );
            Assert.True( document.Dirty );

            document.Update( config => Thickness( config, original ) );
            Assert.False( document.Dirty );

            return Task.CompletedTask;
        } );
    }

    [Fact]
    public async Task TheSavedConfigIsTheNewBaseline( )
    {
        await WithDocument( async ( document, _ ) =>
        {
            var original = document.Config.Drawing.DefaultThickness;
            document.Update( config => Thickness( config, original + 3 ) );
            Assert.True( await document.SaveAsync( ) );
            Assert.False( document.Dirty );

            document.Update( config => Thickness( config, original ) );
            Assert.True( document.Dirty );

            document.Update( config => Thickness( config, original + 3 ) );
            Assert.False( document.Dirty );
        } );
    }

    [Fact]
    public async Task AFailedSaveKeepsTheEditsDirty( )
    {
        await WithDocument( async ( document, store ) =>
        {
            var original = document.Config.Drawing.DefaultThickness;
            var other = new ConfigurationDocument( store );
            await other.LoadAsync( );
            other.Update( config => Thickness( config, original + 5 ) );
            Assert.True( await other.SaveAsync( ) );

            document.Update( config => Thickness( config, original + 3 ) );
            Assert.False( await document.SaveAsync( ) );

            Assert.True( document.Dirty );
            Assert.Equal( original + 3, document.Config.Drawing.DefaultThickness );
        } );
    }

    [Fact]
    public async Task ReloadIsAllowedOnceAnEditIsUndoneButNotBefore( )
    {
        await WithDocument( async ( document, _ ) =>
        {
            var original = document.Config.Drawing.DefaultThickness;
            document.Update( config => Thickness( config, original + 3 ) );
            Assert.False( await document.ReloadAsync( ) );
            Assert.True( document.Dirty );

            document.Update( config => Thickness( config, original ) );
            Assert.True( await document.ReloadAsync( ) );
            Assert.False( document.Dirty );
        } );
    }

    [Fact]
    public async Task DiscardingReturnsToTheLoadedConfig( )
    {
        await WithDocument( async ( document, _ ) =>
        {
            var original = document.Config.Drawing.DefaultThickness;
            document.Update( config => Thickness( config, original + 3 ) );

            Assert.True( await document.ReloadAsync( discard: true ) );

            Assert.False( document.Dirty );
            Assert.Equal( original, document.Config.Drawing.DefaultThickness );
        } );
    }

    [Fact]
    public async Task ADirtyCheckSerializesNothing( )
    {
        await WithDocument( ( document, _ ) =>
        {
            document.Update( config => Thickness( config, config.Drawing.DefaultThickness + 3 ) );
            Assert.True( document.Dirty );

            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var check = 0; check < 100; check++ )
            {
                Assert.True( document.Dirty );
            }

            Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );

            return Task.CompletedTask;
        } );
    }

    /// <summary>
    /// The document counts each time it takes its content from the file, a load, a reload or a discard, and nothing else: an edit, a
    /// refused reload and a save keep the content the controls were made for.
    /// </summary>
    [Fact]
    public async Task TheDocumentCountsEachTimeItTakesItsContentFromTheFile( )
    {
        await WithDocument( async ( document, _ ) =>
        {
            var original = document.Config.Drawing.DefaultThickness;
            Assert.Equal( 1, document.Loads );

            document.Update( config => Thickness( config, original + 3 ) );
            Assert.False( await document.ReloadAsync( ) );
            Assert.True( await document.SaveAsync( ) );
            Assert.Equal( 1, document.Loads );

            Assert.True( await document.ReloadAsync( ) );
            Assert.Equal( 2, document.Loads );

            document.Update( config => Thickness( config, original ) );
            Assert.True( await document.ReloadAsync( discard: true ) );
            Assert.Equal( 3, document.Loads );
        } );
    }
}
