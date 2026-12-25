using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class ImagePersistenceTests
{
    [AvaloniaFact]
    public async Task RecoveredNamedImageReloadUsesTheRecordedSourcePath( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        using var source = new PreviewSession( );
        ImageFeatureTests.ImportScene( source );
        using var writer = new SessionStore( path );
        using var saved = writer.Save( source.Snapshot, 0, source.ImageAssets ).Value;
        Assert.NotNull( saved );
        var profile = directory.File( "profile" );
        await using ( var recovery = PreviewRecoveryStore.Open( profile ) )
        {
            recovery.Load( );
            await recovery.SaveAsync( new( 1, source.Snapshot, path, true ) { Retained = saved } );
        }

        var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: Path.Combine( profile, "settings.json" ) );
        await panel.InitializeRecoveryAsync( );

        session.Execute( CommandNames.RetrySceneImage );
        await session.ImageWork;

        Assert.Single( session.ImageAssets );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Import ) );
        await panel.CloseRecoveryAsync( );
        panel.Dispose( );
        await panel.SettingsSaved;
    }

    [Fact]
    public void RetainedAssetReaderReusesOneEncodedBufferPerSnapshot( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var (drawing, assets) = SessionAssetTests.ImageDrawing( );
        using var store = new SessionStore( directory.File( "Source.wayscriber" ) );
        using var saved = store.Save( drawing, 0, assets ).Value;
        Assert.NotNull( saved );
        using var reader = new PreviewAssetSnapshot( saved.Retain( ), ImmutableDictionary<AssetId, byte[]>.Empty );
        var id = Assert.Single( drawing.Document.Assets ).Key;

        var first = reader.Read( id, CancellationToken.None );
        var second = reader.Read( id, CancellationToken.None );

        Assert.NotNull( first );
        Assert.NotNull( second );
        Assert.True( first.Value.Equals( second.Value ) );
    }

    [AvaloniaFact]
    public async Task DeletedObjectPixelsSurviveNamedSaveRecoveryRestartAndUndo( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Drawing.wayscriber" );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path, OpenPath = path };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        panel.Show( );
        EditingTestHost.Pump( );
        await panel.InitializeRecoveryAsync( );
        session.Restore( Session.Create( ) );
        session.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
        session.Resize( new( 320, 240 ), 1 );
        session.Handle( new PointerMoved( session.Now, new( 160, 120 ), PointerButtons.None, Modifiers.None ) );
        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;
        session.Execute( CommandNames.DeleteSelected );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );

        await panel.SaveDrawingAsync( );
        Assert.True( File.Exists( path ) );
        Assert.Empty( session.ImageAssets );
        await panel.FlushRecoveryAsync( );
        await panel.CloseRecoveryAsync( );
        await using var recovery = PreviewRecoveryStore.Open( directory.Root );
        var restored = recovery.Load( ).Snapshot;
        Assert.NotNull( restored?.Retained );
        Assert.Single( restored.Retained.RetainedAssets );
        Assert.True( restored.Drawing.Histories[restored.Drawing.Document.ActiveScene].Undo.Length >= 2 );
        using var reopened = new PreviewSession( );
        reopened.RetainAssetsRequested = snapshot => restored.Retained with { Session = snapshot };
        reopened.Restore( restored.Drawing );
        Assert.Equal( restored.Drawing.Document.ActiveScene, reopened.Snapshot.Document.ActiveScene );
        var history = reopened.Snapshot.Histories[reopened.Snapshot.Document.ActiveScene];
        Assert.Single( history.Undo[^1].Before.Shapes );
        var undo = HistoryEdits.Undo( reopened.Snapshot, reopened.Snapshot.Document.ActiveScene, reopened.Controller.State.Kinds );
        Assert.True( undo.Success, undo.Refusal.ToString( ) );
        reopened.Resize( new( 320, 240 ), 1 );
        File.Delete( path );
        Directory.Delete( directory.File( "Drawing.assets" ), recursive: true );
        reopened.Execute( CommandNames.Undo );
        Assert.True( !reopened.Snapshot.Document.Active.Shapes.IsEmpty, reopened.Controller.State.Notices.Text );
        Assert.Single( reopened.Snapshot.Document.Active.Shapes );
        reopened.Execute( CommandNames.EnterPenMode );

        await ImageFeatureTests.WaitForPixels( reopened );

        Assert.IsType<ImageShape>( Assert.Single( reopened.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( SKColors.Red, reopened.Target!.GetPixel( 160, 120 ) );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public async Task ReloadRereadsOriginalSessionAndRejectsChangedDimensions( bool mismatch, bool imageObject )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Original.wayscriber" );
        var clipboard = new ImageClipboardTests.ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        using var source = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        source.Resize( new( 320, 240 ), 1 );
        if ( imageObject )
        {
            source.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
            source.Handle( new PointerMoved( source.Now, new( 160, 120 ), PointerButtons.None, Modifiers.None ) );
            source.Execute( CommandNames.PasteShapes );
            await source.ImageWork;
        }
        else
        {
            ImageFeatureTests.ImportScene( source );
        }

        using var writer = new SessionStore( path );
        using var saved = writer.Save( source.Snapshot, 0, source.ImageAssets ).Value;
        Assert.NotNull( saved );
        using var files = new PreviewSessionFiles( directory.Root );
        using var blank = files.Capture( Session.Create( ) );
        using var opened = files.Run( blank, SessionFileAction.Open, path, null, new( ), CancellationToken.None );
        files.Adopt( opened );
        var drawing = opened.Result.Active!.Value.Session;
        if ( mismatch )
        {
            var asset = Assert.Single( drawing.Document.Assets ).Value;
            drawing = drawing with { Document = drawing.Document with { Assets = drawing.Document.Assets.SetItem( asset.Id, asset with { Width = 9 } ) } };
        }

        using var session = new PreviewSession( );
        session.Restore( drawing );
        session.Resize( new( 320, 240 ), 1 );
        session.ReloadImageRequested = request => files.PrepareImageReload( request, session.Snapshot );
        session.Execute( CommandNames.EnterSelectMode );
        session.Execute( CommandNames.SelectAllObjects );
        session.Execute( imageObject ? CommandNames.RetryImageObject : CommandNames.RetrySceneImage );
        await session.ImageWork;
        session.Execute( CommandNames.EnterPenMode );

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Import ) );
        if ( mismatch )
        {
            Assert.Empty( session.ImageAssets );
        }
        else
        {
            Assert.Single( session.ImageAssets );
            await ImageFeatureTests.WaitForPixels( session );
            Assert.Equal( SKColors.Red, session.Target!.GetPixel( 160, 120 ) );
        }
    }

    [AvaloniaFact]
    public async Task SaveAsAndSanitizedCopiesIncludeUnpublishedPixels( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        ImageFeatureTests.ImportScene( session );
        using var files = new PreviewSessionFiles( directory.Root, ( ) => session.ImageAssets );
        using var snapshot = files.Capture( session.Snapshot );
        using var copied = files.Run( snapshot, SessionFileAction.SaveAs, "Copy", null, new( ), CancellationToken.None );
        Assert.True( copied.Result.Success, copied.Result.Error?.ToString( ) );
        Assert.Single( copied.Result.Active!.Value.RetainedAssets );
        copied.Dispose( );
        using var sanitized = files.Run( snapshot, SessionFileAction.Sanitized, "Sanitized", null, new( ), CancellationToken.None, new( 320, 240 ) );
        Assert.True( sanitized.Result.Success, sanitized.Result.Error?.ToString( ) );
        Assert.NotEmpty( sanitized.Result.Active!.Value.RetainedAssets );
        Assert.DoesNotContain( Assert.Single( session.ImageAssets ).Key, sanitized.Result.Active.Value.RetainedAssets.Keys );
        Assert.All( sanitized.Result.Active.Value.Session.Histories.Values, history => Assert.Empty( history.Undo ) );
    }
}
