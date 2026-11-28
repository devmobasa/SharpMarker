using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ImageFeatureTests
{
    [Fact]
    public void ImageEffectsHaveHostHandlers( )
    {
        Type[] effects =
        [
            typeof( InsertImageFile ), typeof( OpenFileDialog ), typeof( LoadImage ), typeof( DecodeObjectImage ),
            typeof( DecodeBackgroundImage ), typeof( InstallObjectPixels ), typeof( InstallBackgroundPixels ), typeof( InstallImageAsset ),
            typeof( CopyShapes ), typeof( ReadPaste ), typeof( ClipboardRead )
        ];

        Assert.All( effects, type => Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[type].Handler ) );
    }

    [AvaloniaFact]
    public async Task ImportedScenePixelsReachTheComposer( )
    {
        using var session = new PreviewSession( );
        ImportScene( session );
        session.Resize( new( 320, 240 ), 1 );

        await WaitForPixels( session );

        Assert.Equal( SKColors.Red, session.Target!.GetPixel( 160, 120 ) );
    }

    [AvaloniaFact]
    public async Task ImportedBytesSurviveSaveRecoveryAndSourceRemoval( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Image.wayscriber" );
        var session = new PreviewSession( );
        var dialogs = new SessionFeatureTests.SessionDialogs { SavePath = path };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        ImportScene( session );

        Assert.True( await panel.FlushRecoveryAsync( ) );
        await panel.SaveDrawingAsync( );
        Assert.True( File.Exists( path ), panel.DrawingStatus );
        using ( var store = new SessionStore( path ) )
        {
            using var saved = store.Load( ).Value;
            Assert.NotNull( saved );
            Assert.Single( saved.RetainedAssets );
        }

        await panel.CloseRecoveryAsync( );
        File.Delete( path );
        Directory.Delete( directory.File( "Image.assets" ), recursive: true );
        await using var recovery = PreviewRecoveryStore.Open( directory.Root );
        var restored = recovery.Load( ).Snapshot;
        Assert.NotNull( restored?.Retained );
        Assert.Single( restored.Retained.RetainedAssets );
    }

    internal static void ImportScene( PreviewSession session )
    {
        var image = ImageImporter.Admit( CanvasExportTests.Png( ), CancellationToken.None );
        Assert.NotNull( image.Asset );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Import, UiText.English.Operations );
        Assert.True( admission.Accepted );
        using var result = OperationCompletion.Of( new ImportedImage( image.Asset, image.Png!, "Picture" ) );
        session.Handle( new Completed( session.Now, admission.Id, result ) );
    }

    internal static async Task WaitForPixels( PreviewSession session )
    {
        for ( var attempt = 0; attempt < Timing.MaximumPolls; attempt++ )
        {
            session.Render( );
            if ( session.Target!.GetPixel( 160, 120 ) == SKColors.Red )
            {
                return;
            }

            await Task.Delay( Timing.PollMilliseconds, TestContext.Current.CancellationToken );
        }
    }

    private static class Timing
    {
        internal const int MaximumPolls = 100;

        internal const int PollMilliseconds = 10;
    }
}
