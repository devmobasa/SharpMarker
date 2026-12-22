using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class ImageSceneTests
{
    [Theory]
    [InlineData( 62, "😀" )]
    [InlineData( 63, "" )]
    public void ImportedNamesKeepWholeCharactersAtTheLimit( int length, string ending )
    {
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 40, 20, 1024 );
        var stem = new string( 'p', length );

        var imported = ImageSceneEdits.Import( Session.Create( ), asset, $"{stem}😀", KindCatalog.Create( ) );

        Assert.Equal( $"{stem}{ending}", imported.Value.Document.Active.Name );
    }

    [Fact]
    public void NumberedImageNamesReserveTheEntireSuffixBeforeCutting( )
    {
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 40, 20, 1024 );
        var stem = new string( 'p', 59 );
        var session = Session.Create( );
        var kinds = KindCatalog.Create( );

        for ( var number = 1; number <= 10; number++ )
        {
            session = ImageSceneEdits.Import( session, asset, $"{stem}😀", kinds ).Value;
        }

        Assert.Equal( $"{stem} (2)", session.Document.Scenes[2].Name );
        Assert.Equal( $"{stem} (10)", session.Document.Active.Name );
    }

    [Fact]
    public void ImportAddsAnActiveNamedImageSceneAndRegistersItsAssetOnce( )
    {
        var session = Session.Create( );
        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 40, 20, 1024 );
        var imported = ImageSceneEdits.Import( session, asset, "Diagram", KindCatalog.Create( ) );
        Assert.True( imported.Success );
        Assert.Equal( 2, imported.Value.Document.Scenes.Length );
        var scene = imported.Value.Document.Scenes.Single( item => item.Id == imported.Value.Document.ActiveScene );
        Assert.Equal( "Diagram", scene.Name );
        Assert.Equal( new ImageBackground( asset.Id ) { Frame = new( 0, 0, 40, 20 ) }, scene.Background );
        Assert.Single( imported.Value.Document.Assets );
        var second = ImageSceneEdits.Import( imported.Value, asset, "Diagram", KindCatalog.Create( ) );
        Assert.True( second.Success );
        Assert.Equal( "Diagram (2)", second.Value.Document.Scenes[^1].Name );
        Assert.Single( second.Value.Document.Assets );
    }

    [Fact]
    public void ANewUniqueImageCannotExceedTheSharedLiveByteBudget( )
    {
        var session = Session.Create( );
        for ( var index = 0; index < 4; index++ )
        {
            var asset = new AssetInfo( new( index.ToString( "x64" ) ), "image/png", 40, 20, 32 * 1024 * 1024 );
            var imported = ImageSceneEdits.Import( session, asset, "Image", KindCatalog.Create( ) );
            Assert.True( imported.Success );
            session = imported.Value;
        }

        var next = new AssetInfo( new( new string( 'f', 64 ) ), "image/png", 40, 20, 1 );
        var refused = ImageSceneEdits.Import( session, next, "Over budget", KindCatalog.Create( ) );
        Assert.False( refused.Success );
        Assert.Same( session, refused.Value );
    }

    [Fact]
    public void RestoringADeletedImageCannotExceedTheLiveBudget( )
    {
        var session = Session.Create( );
        var kinds = KindCatalog.Create( );
        for ( var index = 0; index < 4; index++ )
        {
            var asset = new AssetInfo( new( index.ToString( "x64" ) ), "image/png", 1, 1, 32 * 1024 * 1024 );
            session = ImageSceneEdits.Import( session, asset, "Image", kinds ).Value;
        }

        session = DocumentEdits.Delete( session, session.Document.ActiveScene, DateTimeOffset.UnixEpoch ).Value;

        session = ImageSceneEdits.Import( session, new( new( new string( 'e', 64 ) ), "image/png", 1, 1, 32 * 1024 * 1024 ), "Replacement", kinds ).Value;

        var restored = DocumentEdits.Restore( session, kinds );
        Assert.Equal( EditRefusal.AssetBudget, restored.Refusal );
        Assert.Same( session, restored.Value );
    }

    [Fact]
    public void UndoThatWouldBringBackImagesBeyondTheLiveBudgetIsRefused( )
    {
        var kinds = KindCatalog.Create( );
        var (session, first) = BudgetSessions.ClearedImageThenFullImport( kinds );
        Assert.True( ImageSceneEdits.WithinBudget( session, kinds ) );

        var undone = HistoryEdits.Undo( session, first, kinds );

        Assert.Equal( EditRefusal.AssetBudget, undone.Refusal );
        Assert.Same( session, undone.Value );
    }

    [Fact]
    public void UndoWithinTheBudgetStillBringsTheImageBack( )
    {
        var kinds = KindCatalog.Create( );
        var (session, first) = BudgetSessions.ClearedImageThenFullImport( kinds, importLast: false );

        var undone = HistoryEdits.Undo( session, first, kinds );

        Assert.True( undone.Success );
        Assert.Single( undone.Value.Document.Scenes.Single( scene => scene.Id == first )
            .Shapes );
    }
}
