using System.Text;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class VectorExportSnapshotTests
{
    [AvaloniaFact]
    public async Task PdfSettingsAndSuggestedNameAreCapturedBeforeTheDialog( )
    {
        using var directory = PreviewTemporaryDirectory.ForExports( );

        using var session = new PreviewSession( );

        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );

        var dialogs = new VectorExportTests.ExportDialogs { Pending = pending };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        PreviewTestSteps.ShowPanel( panel );

        var config = PreviewProfile.DefaultConfig;
        var capture = config.Capture with { ScreenshotDirectory = directory.Root, PdfFilenameTemplate = "{board}-{page}" };
        var pdf = config.Pdf with { PageSize = PdfPageSize.Letter, Orientation = PdfOrientation.Portrait };
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config with { Capture = capture, Pdf = pdf } } );

        session.Execute( CommandNames.SaveScenePdf );
        Assert.Equal( directory.File( "Transparent-Page 1.pdf" ), dialogs.SuggestedPath );

        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config } );
        var path = directory.File( "Paper.pdf" );
        pending.SetResult( path );
        await session.VectorWork;

        var output = Encoding.Latin1.GetString( File.ReadAllBytes( path ) );
        Assert.Contains( "/MediaBox [0 0 612 792]", output, StringComparison.Ordinal );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf, "pdf", "/Subtype /Image" )]
    [InlineData( CommandNames.ExportSvgPage, "svg", "data:image/png;base64," )]
    public async Task RetainedImageSurvivesSourceRemovalDuringTheDialog( string command, string extension, string embeddedImage )
    {
        using var directory = PreviewTemporaryDirectory.ForExports( );

        using var source = new PreviewSession( );
        ImageFeatureTests.ImportScene( source );

        using var store = new SessionStore( directory.File( "Source.wayscriber" ) );
        using var saved = store.Save( source.Snapshot, 0, source.ImageAssets ).Value;
        Assert.NotNull( saved );

        using var session = new PreviewSession( );

        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );

        var dialogs = new VectorExportTests.ExportDialogs { Pending = pending };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        PreviewTestSteps.ShowPanel( panel );

        session.Restore( saved.Session );
        session.RetainAssetsRequested = snapshot => saved.Retain( ) with { Session = snapshot };

        session.Execute( command );
        Assert.Equal( 1, dialogs.Calls );

        File.Delete( store.Path );
        Directory.Delete( directory.File( "Source.assets" ), recursive: true );
        var path = directory.File( "Retained." + extension );
        pending.SetResult( path );
        await session.VectorWork;

        var output = Encoding.Latin1.GetString( File.ReadAllBytes( path ) );
        Assert.Contains( embeddedImage, output, StringComparison.Ordinal );
    }
}
