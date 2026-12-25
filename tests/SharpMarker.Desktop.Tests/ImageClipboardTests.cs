using System.Text;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Clipboard;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class ImageClipboardTests
{
    [AvaloniaFact]
    public async Task PendingNotesPasteCannotInsertAnImageInPlaceOfNotes( )
    {
        var clipboard = new ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        Assert.True( admission.Accepted );

        session.Apply( Outcome.With( new ReadPaste( admission.Id, session.Snapshot.Document.ActiveScene, AsNotes: true ) ) );
        await session.ImageWork;

        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        Assert.False( policy.IsBusy( OperationSlot.ShapeClipboard ) );
        Assert.Contains( "Paste as notes is unavailable", session.Notice, StringComparison.Ordinal );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FileClipboardAdmitsOneLocalImageAndRefusesRemoteHosts( bool remote )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Clipboard.png" );
        File.WriteAllBytes( path, TestImages.Png( ) );
        var uri = remote ? "file://remote.invalid/Shared/Clipboard.png" : new Uri( path ).AbsoluteUri;
        var clipboard = new ShapeTransport { Data = new( "public.file-url", Encoding.UTF8.GetBytes( uri ) ) };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );

        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;

        Assert.Equal( remote ? 0 : 1, session.Snapshot.Document.Active.Shapes.Length );
        Assert.Equal( remote ? 0 : 1, session.ImageAssets.Count );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
    }

    [AvaloniaFact]
    public async Task EditableImagesRoundTripWithAssetsFreshIdsAndPasteIdentityOffsets( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Object.png" );
        File.WriteAllBytes( path, TestImages.Png( ) );
        var clipboard = new ShapeTransport( );
        using var source = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        source.ImageFileRequested = _ => Task.FromResult<string?>( path );
        source.Execute( CommandNames.InsertImageObject );
        await source.ImageWork;
        var original = Assert.Single( source.Snapshot.Document.Active.Shapes );
        source.Execute( CommandNames.CopyShapes );
        await source.ImageWork;
        Assert.Equal( "application/x-wayscriber-shapes", clipboard.Data?.Type );
        var wire = ShapeClipboardCodec.Decode( clipboard.Data!.Bytes, CancellationToken.None );
        Assert.NotNull( wire.Value );
        Assert.Single( wire.Value.Assets );

        using var destination = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        destination.Handle( new PointerMoved( destination.Now, new( 400, 350 ), PointerButtons.None, Modifiers.None ) );
        destination.Execute( CommandNames.PasteShapes );
        await destination.ImageWork;
        var first = Assert.IsType<ImageShape>( Assert.Single( destination.Snapshot.Document.Active.Shapes ) );
        Assert.NotEqual( original.Id, first.Id );
        Assert.Single( destination.ImageAssets );
        destination.Execute( CommandNames.PasteShapes );
        await destination.ImageWork;
        var second = destination.Snapshot.Document.Active.Shapes[1];
        Assert.NotEqual( first.Id, second.Id );
        Assert.NotEqual( first.Placement, second.Placement );
    }

    [AvaloniaFact]
    public async Task FailedPublicationUsesLocalFallbackOnlyUntilClipboardChanges( )
    {
        var clipboard = new ShapeTransport { Publish = false };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        session.AddTestScene( );
        session.Execute( CommandNames.EnterSelectMode );
        session.Execute( CommandNames.SelectAllObjects );
        session.Execute( CommandNames.CutShapes );
        await session.ImageWork;
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;
        Assert.Single( session.Snapshot.Document.Active.Shapes );

        clipboard.Identity++;
        session.Execute( CommandNames.PasteShapes );
        await session.ImageWork;
        Assert.Single( session.Snapshot.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public async Task FailedCopyValidationDoesNotCutSelection( )
    {
        var clipboard = new ShapeTransport( );
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        ImageFeatureTests.ImportScene( session );
        var image = Assert.Single( session.Snapshot.Document.Assets ).Value;
        session.Apply( Outcome.With( new InstallImageAsset( image.Id, new byte[] { 1 } ) ) );
        session.ImageFileRequested = _ => Task.FromResult<string?>( null );
        var shape = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = image.Id,
            Size = new( 8, 6 ),
            Placement = default,
            Style = session.Snapshot.Tools.StyleFor( Tool.Image )
        };
        var admission = session.Controller.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        using var pasted = OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( session.Snapshot.Document.ActiveScene, [shape], [], "test" ) );
        session.Handle( new Completed( session.Now, admission.Id, pasted ) );
        session.Execute( CommandNames.EnterSelectMode );
        session.Execute( CommandNames.SelectAllObjects );

        session.Execute( CommandNames.CutShapes );
        await session.ImageWork;

        Assert.Single( session.Snapshot.Document.Active.Shapes );
        Assert.Null( clipboard.Data );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ClipboardPngCreatesObjectOrScene( bool scene )
    {
        var clipboard = new ShapeTransport { Data = new( "image/png", TestImages.Png( ) ) };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );

        session.Execute( scene ? CommandNames.PasteImageScene : CommandNames.PasteShapes );
        await session.ImageWork;

        Assert.Single( session.ImageAssets );
        if ( scene )
        {
            Assert.IsType<ImageBackground>( session.Snapshot.Document.Active.Background );
        }
        else
        {
            Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
        }
    }

    [AvaloniaFact]
    public async Task CopyAsImageRasterizesSelectionWithoutCuttingOrIncludingBoard( )
    {
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        session.AddTestScene( );
        session.Execute( CommandNames.EnterSelectMode );
        session.Execute( CommandNames.SelectAllObjects );

        session.Execute( CommandNames.CopyShapesImage );
        await session.ImageWork;

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.NotNull( png );
        Assert.True( png.Width < PreviewSizes.Width );
        Assert.Equal( ( byte ) 0, png.GetPixel( 0, 0 ).Alpha );
        Assert.Single( session.Snapshot.Document.Active.Shapes );
    }

    internal sealed class ShapeTransport : IPreviewShapeClipboard
    {
        internal PreviewClipboardData? Data { get; set; }

        internal bool Publish { get; init; } = true;

        internal int Identity { get; set; }

        public Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop )
        {
            stop.ThrowIfCancellationRequested( );

            return Task.FromResult( Data is { } data && types.Contains( data.Type ) ? data : null );
        }

        public Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop )
        {
            stop.ThrowIfCancellationRequested( );
            if ( Publish )
            {
                Data = data;
                Identity++;
            }

            return Task.FromResult( Publish );
        }

        public Task<string?> FingerprintAsync( CancellationToken stop ) => Task.FromResult<string?>( Identity.ToString( ) );
    }
}
