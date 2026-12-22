using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class VectorExportTests
{
    [Theory]
    [InlineData( typeof( SavePdf ) )]
    [InlineData( typeof( SaveSvg ) )]
    public void VectorEffectsHaveHostHandlers( Type effect ) =>
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[effect].Handler );

    [Theory]
    [InlineData( "pdf", "*.pdf", "com.adobe.pdf" )]
    [InlineData( "svg", "*.svg", "public.svg-image" )]
    public void NativeSaveDialogUsesTheExportType( string extension, string pattern, string identifier )
    {
        var type = PreviewDialogs.SaveFileType( extension );

        Assert.Contains( pattern, type.Patterns! );
        Assert.Contains( identifier, type.AppleUniformTypeIdentifiers! );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf, 1 )]
    [InlineData( CommandNames.SaveBoardPdf, 2 )]
    [InlineData( CommandNames.SaveAllScenesPdf, 3 )]
    public async Task PdfCommandsExportTheirSharedScopesWithoutSavingTheDrawing( string command, int count )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );

        var dialogs = new ExportDialogs { Path = directory.File( "Chosen.pdf" ) };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), seedOnboarding: false );
        PreviewTestSteps.ShowPanel( panel );

        Populate( session );
        var snapshot = session.Snapshot;

        session.Execute( command );
        await WaitForExport( session );

        Assert.Equal( 1, dialogs.Calls );
        Assert.Equal( "pdf", dialogs.Extension );
        var pdf = Encoding.Latin1.GetString( File.ReadAllBytes( dialogs.Path! ) );
        Assert.StartsWith( "%PDF-", pdf );
        Assert.Equal( count, Regex.Matches( pdf, @"/Type /Page\b" ).Count );
        AssertDrawingUnchanged( snapshot, session );
        Assert.True( session.HasChanges );
        Assert.Equal( count, session.Controller.State.Operations.History[0].Done );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.ExportSvgPage, 1 )]
    [InlineData( CommandNames.ExportSvgBoard, 2 )]
    public async Task SvgCommandsExportOrderedNonblankPages( string command, int count )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );

        var dialogs = new ExportDialogs { Path = directory.File( "Chosen.svg" ) };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), seedOnboarding: false );
        PreviewTestSteps.ShowPanel( panel );

        Populate( session );
        var snapshot = session.Snapshot;

        session.Execute( command );
        await WaitForExport( session );

        Assert.Equal( 1, dialogs.Calls );
        Assert.Equal( "svg", dialogs.Extension );
        var files = OrderedSvgFiles( directory.Root );
        Assert.Equal( count, files.Length );
        Assert.Equal( count == 1 ? ["Chosen.svg"] : new[] { "Chosen-1.svg", "Chosen-2.svg" }, files.Select( System.IO.Path.GetFileName ) );
        Assert.All( files, path => Assert.Equal( "svg", XDocument.Load( path ).Root!.Name.LocalName ) );
        AssertDrawingUnchanged( snapshot, session );
        Assert.True( session.HasChanges );
        Assert.Equal( count, session.Controller.State.Operations.History[0].Done );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf )]
    [InlineData( CommandNames.ExportSvgPage )]
    public async Task CancelingTheSaveDialogLeavesTheDocumentAndDirectoryAlone( string command )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );

        var dialogs = new ExportDialogs( );

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), seedOnboarding: false );
        PreviewTestSteps.ShowPanel( panel );

        session.AddTestScene( );
        var snapshot = session.Snapshot;

        session.Execute( command );
        await WaitForExport( session );

        Assert.Equal( 1, dialogs.Calls );
        Assert.Empty( Directory.GetFiles( directory.Root ) );
        AssertDrawingUnchanged( snapshot, session );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf, "pdf" )]
    [InlineData( CommandNames.ExportSvgPage, "svg" )]
    public async Task ImportedPixelsAreEmbeddedInVectorExports( string command, string extension )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );

        var dialogs = new ExportDialogs { Path = directory.File( "Picture." + extension ) };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), seedOnboarding: false );
        PreviewTestSteps.ShowPanel( panel );

        ImageFeatureTests.ImportScene( session );

        session.Execute( command );
        await WaitForExport( session );

        var output = Encoding.Latin1.GetString( File.ReadAllBytes( dialogs.Path! ) );
        Assert.Contains( extension == "pdf" ? "/Subtype /Image" : "data:image/png;base64,", output, StringComparison.Ordinal );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.SaveScenePdf, "pdf" )]
    [InlineData( CommandNames.ExportSvgPage, "svg" )]
    public async Task MissingImageFailsWithoutReplacingTheDestination( string command, string extension )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var original = new PreviewSession( );
        ImageFeatureTests.ImportScene( original );

        using var session = new PreviewSession( );
        session.Restore( original.Snapshot );

        var path = directory.File( "Keep." + extension );
        File.WriteAllText( path, "existing" );

        var dialogs = new ExportDialogs { Path = path };

        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), seedOnboarding: false );
        PreviewTestSteps.ShowPanel( panel );

        session.Execute( command );
        await WaitForExport( session );

        Assert.Equal( 1, dialogs.Calls );
        Assert.Equal( "existing", File.ReadAllText( path ) );
        Assert.Equal( ActivityState.Failed, session.Controller.State.Operations.History[0].State );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    /// <summary>
    /// A name that was free when the save dialog returned and that another file took before the export was saved fails the export with a
    /// notice, in English and Simplified Chinese, that asks for another name; that file stays.
    /// </summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void ANameTakenAfterTheDialogFailsTheExportWithANoticeAskingForAnotherName( bool svg )
    {
        using var directory = new PreviewTemporaryDirectory( );

        using var session = new PreviewSession( );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        ImmutableArray<PdfScene> pages = [new( snapshot.Document.Active.Id, session.Controller.State.Viewport )];
        OperationRequest request = svg
            ? new SaveSvg( new( 1 ), snapshot, pages, "Chosen", "Board", NumberFiles: false )
            : new SavePdf( new( 1 ), snapshot, pages, "Chosen", "Board", "Page" );
        var job = new PreviewVectorExport( request, 1, session.Controller.ExportColors, session.Controller.State.Config.Pdf, DateTimeOffset.UnixEpoch,
            session.Links.Failures );

        var path = directory.File( svg ? "Chosen.svg" : "Chosen.pdf" );
        var chosen = PreviewChosenFile.Of( path )!;
        File.WriteAllText( path, "theirs" );

        var completion = job.Save( chosen, _ => null, CancellationToken.None, ( _, _ ) => { } );

        Assert.Equal( WorkerNoticeId.ExportNameTaken, Assert.IsType<FixedWorkerNotice>( completion.Failure?.Feedback ).Kind );
        Assert.Contains( "choose another name", completion.Describe( UiText.English ), StringComparison.Ordinal );
        Assert.Contains( "请重新导出并选择其他名称", completion.Describe( UiText.SimplifiedChinese ), StringComparison.Ordinal );
        Assert.Equal( "theirs", File.ReadAllText( path ) );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    internal static void Populate( PreviewSession session )
    {
        session.AddTestScene( );
        session.Execute( CommandNames.ToggleWhiteboard );
        session.AddTestScene( );
        session.Execute( CommandNames.NewScene );
        session.Execute( CommandNames.NewScene );
        session.AddTestScene( );
        session.Execute( CommandNames.PreviousScene );
        session.Execute( CommandNames.PreviousScene );
    }

    private static void AssertDrawingUnchanged( SharpMarker.Domain.Session snapshot, PreviewSession session )
    {
        Assert.Same( snapshot.Document, session.Snapshot.Document );
        Assert.Same( snapshot.Histories, session.Snapshot.Histories );
    }

    private static string[] OrderedSvgFiles( string directory ) => Directory
        .GetFiles( directory, "*.svg" )
        .Order( )
        .ToArray( );

    internal static async Task WaitForExport( PreviewSession session )
    {
        var deadline = DateTime.UtcNow.AddSeconds( Timing.TimeoutSeconds );
        while ( session.Controller.State.Operations.IsBusy( OperationSlot.Export ) && DateTime.UtcNow < deadline )
        {
            await Task.Delay( Timing.PollMilliseconds, TestContext.Current.CancellationToken );
        }

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Export ) );
    }

    internal sealed class ExportDialogs : IPreviewDialogs
    {
        internal string? Path { get; init; }

        internal TaskCompletionSource<string?>? Pending { get; init; }

        internal int Calls { get; private set; }

        internal string? Extension { get; private set; }

        internal string? SuggestedPath { get; private set; }

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath )
        {
            Calls++;
            Extension = extension;
            SuggestedPath = suggestedPath;

            return Pending?.Task ?? Task.FromResult( Path );
        }

        public Task<string?> OpenDrawingAsync( Window owner )
        {
            throw new InvalidOperationException( );
        }

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner )
        {
            throw new InvalidOperationException( );
        }
    }

    private static class Timing
    {
        internal const int TimeoutSeconds = 10;

        internal const int PollMilliseconds = 10;
    }
}
