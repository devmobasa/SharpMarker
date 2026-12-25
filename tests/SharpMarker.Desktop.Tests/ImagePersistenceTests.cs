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
