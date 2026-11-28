using System.Collections.Immutable;
using System.Security.Cryptography;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SessionAssetTests
{
    [Fact]
    public void RecoveryCodecAdmitsSharedAssetMetadata( )
    {
        var (drawing, _) = ImageDrawing( );

        var encoded = PreviewRecoveryCodec.Encode( new( 1, drawing, null, true ) );
        var decoded = PreviewRecoveryCodec.Decode( encoded );

        Assert.Equal( drawing.Document.Assets, decoded.Drawing.Document.Assets );
        Assert.Equal( drawing.Document.Active.Background, decoded.Drawing.Document.Active.Background );
    }

    [Fact]
    public async Task RecoveryOwnsAssetsAcrossSourceRemovalAndBackupFallback( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = ImageDrawing( );
        var sourcePath = directory.File( "Source.wayscriber" );
        using var source = new SessionStore( sourcePath );
        var saved = source.Save( drawing, 0, assets );
        using var retained = saved.Value;
        Assert.True( saved.Success, saved.Error?.ToString( ) );

        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, drawing, sourcePath, true ) { Retained = retained } );
            var blank = Session.Create( );
            await recovery.SaveAsync( new( 2, blank, null, true ) );
        }

        Directory.Delete( directory.File( "Source.assets" ), recursive: true );
        File.Delete( sourcePath );
        File.WriteAllText( directory.File( "recovery.json" ), "{broken" );
        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var recovered = reopened.Load( ).Snapshot;
        Assert.NotNull( recovered );
        Assert.Equal( drawing.Info.Id, recovered.Drawing.Info.Id );
        Assert.NotNull( recovered.Retained );
        var asset = Assert.Single( recovered.Retained.RetainedAssets );
        using var buffer = new MemoryStream( );
        asset.Value.CopyTo( buffer, TestContext.Current.CancellationToken );
        Assert.Equal( assets[asset.Key], buffer.ToArray( ) );
    }

    [Fact]
    public async Task AssetCheckpointCanRetryAfterItsMetadataPublicationFailed( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = ImageDrawing( );
        using var source = new SessionStore( directory.File( "Source.wayscriber" ) );
        using var retained = source.Save( drawing, 0, assets ).Value;
        var fail = true;
        await using var recovery = PreviewRecoveryStore.Open( directory.Root, ( path, bytes ) =>
        {
            if ( fail )
            {
                throw new IOException( "Injected metadata failure" );
            }

            PreviewFileIO.Publish( path, bytes );
        } );
        recovery.Load( );
        var snapshot = new PreviewRecoverySnapshot( 1, drawing, null, true ) { Retained = retained };
        await Assert.ThrowsAsync<IOException>( ( ) => recovery.SaveAsync( snapshot ) );
        fail = false;

        await recovery.SaveAsync( snapshot );

        Assert.True( File.Exists( directory.File( "recovery.json" ) ) );
    }

    [Fact]
    public async Task RecoveryRetainsHistoryOnlyAssetsAndCollectsOnlySupersededCheckpoints( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = ImageDrawing( );
        var before = drawing.Document.Active;
        var after = before with { Background = new InheritBackground( ) };
        drawing = drawing with
        {
            Document = drawing.Document with { Scenes = drawing.Document.Scenes.Replace( before, after ) },
            Histories = drawing.Histories.SetItem( before.Id, new( [new( "Remove image", before, after )], [] ) )
        };
        using var source = new SessionStore( directory.File( "Source.wayscriber" ) );
        using var retained = source.Save( drawing, 0, assets ).Value;
        Assert.NotNull( retained );
        await using ( var recovery = PreviewRecoveryStore.Open( directory.Root ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, drawing, null, true ) { Retained = retained } );
            await recovery.SaveAsync( new( 2, drawing, null, true ) { Retained = retained } );
            await recovery.SaveAsync( new( 3, drawing, null, true ) { Retained = retained } );
        }

        Assert.Equal( 2, Directory.GetFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ).Length );
        Assert.Equal( 2, Directory.GetDirectories( directory.File( "recovery-sessions" ), "*.assets" ).Length );
        await using var reopened = PreviewRecoveryStore.Open( directory.Root );
        var restored = reopened.Load( ).Snapshot;
        Assert.NotNull( restored?.Retained );
        Assert.Single( restored.Retained.RetainedAssets );
        Assert.Single( restored.Drawing.Histories[before.Id].Undo );
    }

    [AvaloniaFact]
    public async Task QuitDiscardRetainsTheSavedImageSessionAndItsAssets( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = ImageDrawing( );
        var path = directory.File( "Image.wayscriber" );
        using var source = new SessionStore( path );
        using var retained = source.Save( drawing, 0, assets ).Value;
        var session = new PreviewSession( );
        var dialogs = new SessionFeatureTests.SessionDialogs { OpenPath = path, Decision = UnsavedDecision.Discard };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        await panel.OpenDrawingAsync( );
        session.AddTestScene( );

        await panel.RequestQuitAsync( );

        await using var recovery = PreviewRecoveryStore.Open( directory.Root );
        var restored = recovery.Load( ).Snapshot;
        Assert.NotNull( restored?.Retained );
        Assert.Single( restored.Drawing.Document.Assets );
        Assert.False( restored.HasChanges );
    }

    [Fact]
    public async Task DamagedMetadataDoesNotBlockANewAssetSessionAtTheSameRecoveryRevision( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = ImageDrawing( );
        using var source = new SessionStore( directory.File( "Source.wayscriber" ) );
        using var retained = source.Save( drawing, 0, assets ).Value;
        await using ( var first = PreviewRecoveryStore.Open( directory.Root ) )
        {
            first.Load( );
            await first.SaveAsync( new( 1, drawing, null, true ) { Retained = retained } );
        }

        File.WriteAllText( directory.File( "recovery.json" ), "{broken" );
        var next = drawing with { Info = drawing.Info with { Id = Guid.NewGuid( ) } };
        await using var restarted = PreviewRecoveryStore.Open( directory.Root );
        Assert.Null( restarted.Load( ).Snapshot );

        await restarted.SaveAsync( new( 1, next, null, true ) { Retained = retained } );

        Assert.Equal( next.Info.Id, PreviewRecoveryCodec.Decode( File.ReadAllBytes( directory.File( "recovery.json" ) ) ).Drawing.Info.Id );
        Assert.Equal( 2, Directory.GetFiles( directory.File( "recovery-sessions" ), "*.wayscriber" ).Length );
    }

    internal static (Session Drawing, Dictionary<AssetId, byte[]> Assets) ImageDrawing( )
    {
        byte[] bytes = [1, 2, 3, 4];
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( bytes ) ) );
        var drawing = Session.Create( );
        var page = Scene.Create( "Picture", new ImageBackground( id ) { Frame = new( 0, 0, 1, 1 ) }, BoardId.Whiteboard );
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( id, new( id, "image/png", 1, 1, bytes.Length ) );
        var document = (drawing.Document with { Scenes = [page, drawing.Document.Active], Assets = assets }).Activate( page.Id );

        return (drawing with { Document = document, Histories = drawing.Histories.Add( page.Id, SceneHistory.Empty ) }, new( ) { [id] = bytes });
    }
}
