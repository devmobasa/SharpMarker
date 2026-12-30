using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed partial class SessionLibraryTests
{
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ClearToolStateUsesConfiguredDefaultsAndPolicyAndKeepsBoardsPagesHistoryAndImages( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        using var store = new SessionStore( path );
        using var original = store.Load( ).Value!;
        var page = original.Session.Document.Active;
        var edited = HistoryEdits.Commit( original.Session, page.Id, page with { Name = "Notes" }, "Rename page", KindCatalog.Create( ) ).Value;
        edited = edited with { RecentColors = [new Rgba( 1, 2, 3, 255 )] };
        using var before = store.SaveRetained( original with { Session = edited }, null ).Value!;
        var config = new AppConfig
        {
            Drawing = new( ) { DefaultThickness = 17, SmoothingPasses = 3 },
            Session = new( ) { Compress = SessionCompression.On }
        };

        var result = new SessionLibrary( Catalogue ).ClearToolState( path, config );

        Assert.True( result.Success, result.Error?.ToString( ) );
        Assert.False( result.Partial );
        Assert.Equal( "Lecture 4", Assert.Single( result.Items ).Entry.DisplayName );
        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( path )[..2] );
        using var reopened = new SessionStore( path );
        using var after = reopened.Load( ).Value!;
        Assert.Equal( 17, after.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 3, after.Session.Tools.SmoothingPasses );
        Assert.Empty( after.Session.RecentColors );
        Assert.Equal( before.Session.Document.Boards, after.Session.Document.Boards );
        Assert.Equal( before.Session.Document.Scenes.Length, after.Session.Document.Scenes.Length );
        Assert.Equal( "Notes", after.Session.Document.Active.Name );
        Assert.Single( after.Session.Histories[page.Id].Undo );
        Assert.Single( after.RetainedAssets );
        Assert.True( HistoryEdits.Undo( after.Session, page.Id, KindCatalog.Create( ) ).Success );
    }

    [Fact]
    public void ClearToolStateRefusesOwnedOrDamagedSessionsWithoutChangingTheirFiles( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var library = new SessionLibrary( Catalogue, files: FastLocks.Operations );
        var before = File.ReadAllBytes( path );
        using ( SessionStore.TryAcquireOwnership( path ) )
        {
            Assert.Equal( SessionLibraryError.InUse, library.ClearToolState( path, new( ) ).Error );
            Assert.Equal( before, File.ReadAllBytes( path ) );
        }

        File.WriteAllText( path, "damaged" );
        Assert.Equal( SessionLibraryError.Unreadable, library.ClearToolState( path, new( ) ).Error );
        Assert.Equal( "damaged", File.ReadAllText( path ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ClearToolStateReportsAnUnflushedSaveAsAnUnconfirmedPartialPublication( )
    {
        var path = Saved( "Lecture", "Lecture 4" );
        var durable = FileOperations.Durable;
        var published = false;
        var files = durable with
        {
            Move = ( source, destination, replace ) =>
            {
                durable.Move( source, destination, replace );
                published |= destination == path;
            },
            FlushDirectory = folder =>
            {
                if ( published )
                {
                    throw new IOException( "Injected save flush failure." );
                }

                durable.FlushDirectory( folder );
            }
        };

        var result = new SessionLibrary( Catalogue, files: files ).ClearToolState( path, new( ) );

        Assert.False( result.Success );
        Assert.True( result.Partial );
        Assert.Equal( path, result.UnconfirmedPublication?.Entry.Path );
    }
}
