using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Wayscriber.Interaction;

namespace Wayscriber.Desktop.Tests;

public sealed class PanelControlsUtilityTests
{
    [AvaloniaFact]
    public void UtilityWindowKeepsCompactControlsAndDropsPrototypeToolRows( )
    {
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        panel.Show( );
        EditingTestHost.Pump( );

        var labels = panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Select( button => button.Content as string )
            .Where( label => label is not null )
            .ToHashSet( StringComparer.Ordinal );

        foreach ( var expected in new[] { "Draw", "Pass through", "Hide", "Settings…", "Hide controls", "Quit" } )
        {
            Assert.Contains( expected, labels );
        }

        foreach ( var removed in new[]
        {
            "Show", "Open drawing…", "Save drawing", "Save as…", "Export PNG…", "Capture display PNG",
            "Pen", "Highlighter", "Rectangle", "Arrow", "Select", "Text", "Eraser",
            "Clear (E)", "Test scene", "Red", "Blue", "Yellow", "White", "Thin", "Medium", "Thick"
        } )
        {
            Assert.DoesNotContain( removed, labels );
        }
    }

    [AvaloniaFact]
    public void ShowDrawingOpensFromHiddenAndPassThroughWithoutTogglingOff( )
    {
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        panel.Show( );
        EditingTestHost.Pump( );

        panel.ShowDrawing( );
        EditingTestHost.Pump( );

        Assert.True( panel.IsDrawing );
        Assert.True( panel.IsInkVisible );

        panel.ShowDrawing( );
        EditingTestHost.Pump( );

        Assert.True( panel.IsDrawing );
        Assert.True( panel.IsInkVisible );

        panel.PassThrough( );
        EditingTestHost.Pump( );

        Assert.False( panel.IsDrawing );
        Assert.True( panel.IsInkVisible );

        panel.ShowDrawing( );
        EditingTestHost.Pump( );

        Assert.True( panel.IsDrawing );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FileActionRehidesControlsOnlyWhenTheyStartedHidden( bool startedVisible )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var observedVisibleDuringDialog = false;
        var dialogs = new PickerDialogs
        {
            SavePath = directory.File( "saved.wayscriber" ),
            OnDialog = owner => observedVisibleDuringDialog = owner.IsVisible
        };

        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        await panel.InitializeOwnerAsync( initializeShortcuts: false );
        if ( startedVisible )
        {
            panel.ShowControls( );
            EditingTestHost.Pump( );
        }

        await panel.SaveDrawingAsync( );
        EditingTestHost.Pump( );

        Assert.True( observedVisibleDuringDialog );
        Assert.Equal( startedVisible, panel.IsVisible );

        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( "save", true )]
    [InlineData( "save", false )]
    [InlineData( "export", true )]
    [InlineData( "open-cancel", true )]
    [InlineData( "open-cancel", false )]
    public async Task TrayFileActionRestoresOverlayModeWhenControlsStartedHidden( string action, bool drawing )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var dialogs = new PickerDialogs
        {
            SavePath = action == "export" ? directory.File( "exported.png" ) : directory.File( "saved.wayscriber" )
        };

        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        await panel.InitializeOwnerAsync( initializeShortcuts: false );
        if ( drawing )
        {
            panel.ShowDrawing( );
        }
        else
        {
            panel.PassThrough( );
        }

        EditingTestHost.Pump( );
        Assert.False( panel.IsVisible );
        Assert.True( panel.IsInkVisible );
        Assert.Equal( drawing, panel.IsDrawing );

        if ( action == "save" )
        {
            await panel.SaveDrawingAsync( );
        }
        else if ( action == "export" )
        {
            await panel.ExportPngAsync( );
        }
        else
        {
            await panel.OpenDrawingAsync( );
        }

        EditingTestHost.Pump( );

        Assert.False( panel.IsVisible );
        Assert.True( panel.IsInkVisible );
        Assert.Equal( drawing, panel.IsDrawing );

        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task TraySaveFromHiddenOverlayStaysHiddenAfterRehidingControls( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var dialogs = new PickerDialogs { SavePath = directory.File( "saved.wayscriber" ) };

        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        await panel.InitializeOwnerAsync( initializeShortcuts: false );
        EditingTestHost.Pump( );

        await panel.SaveDrawingAsync( );
        EditingTestHost.Pump( );

        Assert.False( panel.IsVisible );
        Assert.False( panel.IsInkVisible );

        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public async Task SessionOpenRehidesControlsOnlyWhenTheyStartedHidden( bool startedVisible, bool unsavedPrompt )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var observedVisibleDuringDialog = false;
        var dialogs = new PickerDialogs
        {
            OpenPath = unsavedPrompt ? directory.File( "other.wayscriber" ) : null,
            Decision = UnsavedDecision.Cancel,
            OnDialog = owner => observedVisibleDuringDialog = owner.IsVisible
        };

        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        await panel.InitializeOwnerAsync( initializeShortcuts: false );
        if ( unsavedPrompt )
        {
            session.AddTestScene( );
        }

        if ( startedVisible )
        {
            panel.ShowControls( );
            EditingTestHost.Pump( );
        }

        var admission = session.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        session.Apply( Outcome.With( new SessionFileRequest( admission.Id, SessionFileAction.Open, null, session.Snapshot ) ) );
        await SessionFeatureTests.WaitForSessionOperation( session );
        await panel.SessionWork;
        EditingTestHost.Pump( );

        Assert.True( observedVisibleDuringDialog );
        Assert.Equal( startedVisible, panel.IsVisible );

        await panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false, "image" )]
    [InlineData( true, "image" )]
    [InlineData( false, "pdf" )]
    [InlineData( true, "pdf" )]
    [InlineData( false, "vector" )]
    [InlineData( true, "vector" )]
    [InlineData( false, "recording-cancel" )]
    [InlineData( true, "recording-cancel" )]
    public async Task ChoosersRehideControlsOnlyWhenTheyStartedHidden( bool startedVisible, string kind )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var observedVisibleDuringDialog = false;
        var dialogs = new PickerDialogs { OnDialog = owner => observedVisibleDuringDialog = owner.IsVisible };

        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, dialogs, directory.File( "settings.json" ), windowedSample: false );
        using var closing = PanelTestFactory.Closing( panel );
        using var menuBar = new PreviewMenu( Application.Current!, panel, session );
        await panel.InitializeOwnerAsync( initializeShortcuts: false );
        if ( startedVisible )
        {
            panel.ShowControls( );
            EditingTestHost.Pump( );
        }

        var stop = TestContext.Current.CancellationToken;
        if ( kind == "image" )
        {
            Assert.Null( await session.ImageFileRequested!( stop ) );
        }
        else if ( kind == "pdf" )
        {
            Assert.Null( await session.PdfFileRequested!( stop ) );
        }
        else if ( kind == "vector" )
        {
            Assert.Null( await session.VectorFileRequested!( new( "Export SVG", "svg", "drawing.svg" ), stop ) );
        }
        else
        {
            Assert.Null( await session.RecordingDisplayRequested!( uint.MaxValue, stop ) );
        }

        EditingTestHost.Pump( );

        Assert.True( observedVisibleDuringDialog );
        Assert.Equal( startedVisible, panel.IsVisible );

        await panel.CloseRecoveryAsync( );
    }

    [Fact]
    public void PermissionRelaunchPassesBackgroundWhenOverlayWasHidden( )
    {
        var hidden = PreviewPermissionHelper.RelaunchStart( "/Applications/Wayscriber.app", PermissionRelaunchOverlay.Hidden );
        var drawing = PreviewPermissionHelper.RelaunchStart( "/Applications/Wayscriber.app", PermissionRelaunchOverlay.Drawing );
        var passThrough = PreviewPermissionHelper.RelaunchStart( "/Applications/Wayscriber.app", PermissionRelaunchOverlay.PassThrough );

        Assert.Equal( ["-n", "/Applications/Wayscriber.app", "--args", "--background"], hidden.ArgumentList );
        Assert.Equal( ["-n", "/Applications/Wayscriber.app", "--args", "--resume-drawing"], drawing.ArgumentList );
        Assert.Equal( ["-n", "/Applications/Wayscriber.app", "--args", "--resume-pass-through"], passThrough.ArgumentList );
    }

    private sealed class PickerDialogs : IPreviewDialogs, IPreviewImagePicker, IPreviewPdfPicker, IPreviewRecordingPicker
    {
        internal string? OpenPath { get; set; }

        internal string? SavePath { get; set; }

        internal UnsavedDecision Decision { get; set; } = UnsavedDecision.Discard;

        internal Action<Window>? OnDialog { get; set; }

        public Task<string?> OpenDrawingAsync( Window owner )
        {
            OnDialog?.Invoke( owner );

            return Task.FromResult( OpenPath );
        }

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath )
        {
            OnDialog?.Invoke( owner );

            return Task.FromResult( SavePath );
        }

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner )
        {
            OnDialog?.Invoke( owner );

            return Task.FromResult( Decision );
        }

        public Task<string?> OpenImageAsync( Window owner )
        {
            OnDialog?.Invoke( owner );

            return Task.FromResult<string?>( null );
        }

        public Task<string?> OpenPdfAsync( Window owner )
        {
            OnDialog?.Invoke( owner );

            return Task.FromResult<string?>( null );
        }

        public Task<PreviewDisplay?> ChooseRecordingDisplayAsync( Window owner, IReadOnlyList<PreviewDisplay> displays, PreviewDisplay? selected,
            CancellationToken stop )
        {
            OnDialog?.Invoke( owner );

            return Task.FromResult<PreviewDisplay?>( null );
        }
    }
}
