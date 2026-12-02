using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PdfImportTests
{
    [Fact]
    public void PdfImportHasAHostHandler( ) =>
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[typeof( ImportPdfFile )].Handler );

    [AvaloniaFact]
    public async Task ASessionWithoutAPdfOpenerAnswersThatImportIsNotAvailable( )
    {
        using var session = new PreviewSession( );
        session.PdfFileRequested = _ => Task.FromResult<string?>( "Chosen.pdf" );
        var boards = session.Snapshot.Document.Boards;

        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;

        Assert.Equal( $"PDF import is not available yet in {PreviewBuild.BuildName}.", session.Controller.State.Notices.Text );
        Assert.Equal( boards, session.Snapshot.Document.Boards );
    }

    [AvaloniaFact]
    public async Task DpiIsCapturedBeforeTheChooserAndPagesRenderOnAWorker( )
    {
        using var session = new PreviewSession( );
        using var document = new PdfImportAdmissionTests.PdfDocumentFake( );
        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        session.PdfFileRequested = _ => pending.Task;
        session.PdfImporter = new( _ => document );
        var config = PreviewProfile.DefaultConfig;
        var pdf = config.Pdf with { ImportDpi = 72 };
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config with { Pdf = pdf } } );
        var owner = Environment.CurrentManagedThreadId;

        session.Execute( CommandNames.ImportPdf );
        session.ApplyPreferences( PreviewPreferences.Defaults with { Authored = config with { Pdf = pdf with { ImportDpi = 300 } } } );
        pending.SetResult( "Chosen.pdf" );
        await session.PdfWork;

        Assert.Equal( 72, document.Dpi );
        Assert.NotEqual( owner, document.RenderThread );
        Assert.Equal( 3, session.Snapshot.Document.PagesOf( session.Snapshot.Document.ActiveBoard.Id ).Count( ) );
        Assert.Equal( 3, ImportActivity( session ).Done );
    }

    [AvaloniaFact]
    public async Task NativePickerImportsANewBoardAndRetainsItsPixels( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "CoreGraphics requires macOS." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( ) { PdfImporter = new( MacPdfDocument.Open ) };
        var dialogs = new PdfDialogs { Path = PdfImportNativeTests.WritePdf( directory ) };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        VectorExportTests.ShowPanel( panel );
        session.AddTestScene( );
        var before = session.Snapshot.Document;

        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;
        EditingTestHost.Pump( );

        Assert.Equal( 1, dialogs.Calls );
        Assert.Equal( before.Boards.Length + 1, session.Snapshot.Document.Boards.Length );
        Assert.Equal( "-chosen ü", session.Snapshot.Document.ActiveBoard.Name );
        Assert.Equal( "Page 1", session.Snapshot.Document.Active.Name );
        Assert.IsType<ImageBackground>( session.Snapshot.Document.Active.Background );
        Assert.Single( session.ImageAssets );
        Assert.True( session.HasChanges );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.PdfImport ) );
        Assert.Equal( 1, ImportActivity( session ).Done );
        Assert.True( panel.IsDrawing );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CanceledOrDamagedPdfLeavesTheDocumentUnchanged( bool damaged )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "broken.pdf" );
        File.WriteAllText( path, "broken" );
        using var session = new PreviewSession( );
        session.PdfFileRequested = _ => Task.FromResult( damaged ? path : null );
        session.PdfImporter = new( OpenDamaged );
        var before = session.Snapshot;
        var damage = session.Controller.UiText.Workers.Messages[WorkerNoticeId.PdfDamaged];

        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;

        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
        Assert.Empty( session.ImageAssets );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.PdfImport ) );
        var history = session.Controller.State.Operations.History;
        Assert.Equal( damaged ? ActivityState.Failed : ActivityState.Cancelled, history[0].State );
        Assert.Equal( damaged, session.Controller.State.Notices.Text?.Contains( damage, StringComparison.Ordinal ) == true );
        Assert.DoesNotContain( "available", session.Controller.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }

    /// <summary>An opener that finds no PDF in the file, as the native one does for a damaged file.</summary>
    private static IPreviewPdfDocument OpenDamaged( string path )
    {
        throw new InvalidDataException( $"{path} is not a PDF." );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task HideOrReplacementRejectsLatePickerWithoutReveal( bool replace )
    {
        using var host = new DisplayTestHost( );
        var picker = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        host.Session.PdfFileRequested = _ => picker.Task;
        host.Draw( );
        host.Session.Execute( CommandNames.ImportPdf );
        var work = host.Session.PdfWork;
        Assert.True( host.Session.Controller.State.Operations.IsBusy( OperationSlot.PdfImport ) );
        Assert.False( host.Panel.IsInkVisible );
        if ( replace )
        {
            host.Session.Restore( Session.Create( ) );
        }
        else
        {
            host.Panel.HideOverlay( );
        }

        var before = host.Session.Snapshot.Document;
        picker.SetResult( "must-not-open.pdf" );
        await work;
        EditingTestHost.Pump( );

        Assert.Same( before, host.Session.Snapshot.Document );
        Assert.Empty( host.Session.ImageAssets );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task RenderingRestoresProgressAndEscapeOrDisposalRejectsLatePixels( bool dispose )
    {
        using var host = new DisplayTestHost( );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var release = new ManualResetEventSlim( );
        using var document = new PdfImportAdmissionTests.PdfDocumentFake
        {
            Rendering = _ =>
            {
                started.TrySetResult( );
                release.Wait( TestContext.Current.CancellationToken );
            }
        };
        host.Session.PdfImporter = new( _ => document );
        host.Session.PdfFileRequested = _ => Task.FromResult<string?>( "chosen.pdf" );
        host.Draw( );
        var before = host.Session.Snapshot.Document;
        host.Session.Execute( CommandNames.ImportPdf );
        var work = host.Session.PdfWork;
        try
        {
            await started.Task.WaitAsync( TimeSpan.FromSeconds( Timing.TimeoutSeconds ), TestContext.Current.CancellationToken );
            EditingTestHost.Pump( );
            host.Complete( );
            Assert.True( host.Panel.IsDrawing );
            Assert.True( host.Displays.HasInput );
            if ( dispose )
            {
                host.Panel.Dispose( );
            }
            else
            {
                host.Session.Handle( new KeyEvent( host.Session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
                Assert.Equal( ActivityState.Cancelled, host.Session.Controller.State.Operations.History[0].State );
            }
        }
        finally
        {
            release.Set( );
            await work;
        }

        Assert.Same( before, host.Session.Snapshot.Document );
        Assert.Empty( host.Session.ImageAssets );
        Assert.True( document.Disposed );
        if ( !dispose )
        {
            Assert.False( host.Session.Controller.State.Operations.IsBusy( OperationSlot.PdfImport ) );
        }
    }

    private static ActivityEntry ImportActivity( PreviewSession session )
    {
        var history = session.Controller.State.Operations.History;

        return Enumerable
            .Range( 0, history.Count )
            .Select( index => history[index] )
            .Single( entry => entry.Kind == OperationSlot.PdfImport );
    }

    internal sealed class PdfDialogs : IPreviewDialogs, IPreviewPdfPicker
    {
        internal string? Path { get; init; }

        internal int Calls { get; private set; }

        public Task<string?> OpenPdfAsync( Window owner )
        {
            Calls++;

            return Task.FromResult( Path );
        }

        public Task<string?> OpenDrawingAsync( Window owner ) => throw new InvalidOperationException( );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => throw new InvalidOperationException( );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => throw new InvalidOperationException( );
    }

    private static class Timing
    {
        internal const int TimeoutSeconds = 10;
    }
}
