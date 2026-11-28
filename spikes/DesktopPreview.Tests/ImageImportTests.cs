using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ImageImportTests
{
    [AvaloniaFact]
    public async Task ImageChooserUsesSuppressionAndExplicitHidePreventsALateReveal( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Chosen.png" );
        File.WriteAllBytes( path, CanvasExportTests.Png( ) );
        using var host = new DisplayTestHost( );
        var picker = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        host.Session.ImageFileRequested = _ => picker.Task;
        host.Draw( );

        host.Session.Execute( CommandNames.InsertImageObject );
        var work = host.Session.ImageWork;
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        host.Panel.HideOverlay( );
        picker.SetResult( path );
        await work;
        EditingTestHost.Pump( );

        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ChosenPngCreatesEditableObjectOrImageScene( bool scene )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Chosen.png" );
        File.WriteAllBytes( path, CanvasExportTests.Png( ) );
        using var session = new PreviewSession( );
        session.ImageFileRequested = _ => Task.FromResult<string?>( path );
        session.Resize( new( 320, 240 ), 2 );

        session.Execute( scene ? CommandNames.ImportImageScene : CommandNames.InsertImageObject );
        await session.ImageWork;

        Assert.Single( session.Snapshot.Document.Assets );
        Assert.Single( session.ImageAssets );
        if ( scene )
        {
            Assert.IsType<ImageBackground>( session.Snapshot.Document.Active.Background );
            Assert.Equal( "Chosen", session.Snapshot.Document.Active.Name );
        }
        else
        {
            var image = Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
            Assert.Equal( new Size2( 4, 3 ), image.Size );
            Assert.Single( session.Snapshot.Histories[session.Snapshot.Document.ActiveScene].Undo );
            session.Execute( CommandNames.Undo );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            session.Execute( CommandNames.Redo );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CanceledOrDamagedImageLeavesDocumentUnchangedAndReleasesSlot( bool damaged )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "bad.png" );
        File.WriteAllText( path, "invalid image" );
        using var session = new PreviewSession( );
        session.ImageFileRequested = _ => Task.FromResult( damaged ? path : null );
        var before = session.Snapshot.Document;

        session.Execute( CommandNames.InsertImageObject );
        await session.ImageWork;

        Assert.Same( before, session.Snapshot.Document );
        Assert.Empty( session.ImageAssets );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
    }

    [AvaloniaFact]
    public async Task ChosenJpegRetainsItsOriginalEncoding( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var bitmap = new SKBitmap( 8, 6 );
        bitmap.Erase( SKColors.Blue );
        using var jpeg = bitmap.Encode( SKEncodedImageFormat.Jpeg, 90 );
        var bytes = jpeg.ToArray( );
        var path = directory.File( "Chosen.jpg" );
        File.WriteAllBytes( path, bytes );
        using var session = new PreviewSession( );
        session.ImageFileRequested = _ => Task.FromResult<string?>( path );

        session.Execute( CommandNames.InsertImageObject );
        await session.ImageWork;

        Assert.Equal( "image/jpeg", Assert.Single( session.Snapshot.Document.Assets ).Value.MediaType );
        Assert.Equal( bytes, Assert.Single( session.ImageAssets ).Value );
    }

    [AvaloniaFact]
    public async Task ControllerReplacementRejectsLatePickerResult( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Chosen.png" );
        File.WriteAllBytes( path, CanvasExportTests.Png( ) );
        var picker = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var session = new PreviewSession( );
        session.ImageFileRequested = _ => picker.Task;
        session.Execute( CommandNames.InsertImageObject );
        var work = session.ImageWork;
        session.Restore( Session.Create( ) );

        picker.SetResult( path );
        await work;

        Assert.Empty( session.ImageAssets );
        Assert.Empty( session.Snapshot.Document.Assets );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
    }
}
