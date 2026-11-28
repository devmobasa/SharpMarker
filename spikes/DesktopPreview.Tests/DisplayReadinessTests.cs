using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class DisplayReadinessTests
{
    [AvaloniaFact]
    public void HideDuringNativePlacementCannotLeaveAPendingDrawIntention( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.Placed = ( ) =>
        {
            host.Displays.Placed = null;
            host.Panel.HideOverlay( );
        };

        host.Panel.ToggleDrawing( );
        Assert.False( host.Panel.IsInkVisible );
        host.Panel.ToggleDrawing( );
        Assert.True( host.Panel.IsInkVisible );
        EditingTestHost.Pump( );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void DisplayActionsAfterDisposalDoNotReadNativeStateOrRevealInk( )
    {
        using var host = new DisplayTestHost( );
        host.Panel.Dispose( );
        var reads = host.Displays.Reads;
        host.Panel.SelectDisplay( DisplayTestHost.External.Id );
        host.Panel.RefreshDisplays( );
        host.Panel.ToggleDrawing( );
        Assert.Equal( reads, host.Displays.Reads );
        Assert.False( host.Panel.IsInkVisible );
    }

    [AvaloniaFact]
    public void ShortcutUsesTheSameFrameBarrierAndSecondPressCancelsPreparation( )
    {
        using var host = new DisplayTestHost( );
        using var shortcut = new PreviewShortcutDelivery( host.Panel.ToggleDrawing, callback => callback( ) );
        shortcut.Post( true );
        shortcut.Post( false );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        var frame = host.Composition.Pending.Dequeue( );
        shortcut.Post( true );
        shortcut.Post( false );
        frame.SetResult( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public async Task SuccessfulOpenWaitsForItsOwnPresentedFrame( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var original = new PreviewSession( );
        original.AddTestScene( );
        var path = directory.File( "open.wayscriber" );
        SavedDrawings.Save( path, original.Snapshot );
        var composition = new DeferredComposition( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, dialogs: new OpenDialogs( path ),
            settingsPath: directory.File( "settings.json" ), composition: composition );
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                await panel.InitializeRecoveryAsync( );
            }

            panel.Show( );
            EditingTestHost.Pump( );
            var previous = composition.Pending.Dequeue( );
            await panel.OpenDrawingAsync( );
            previous.SetResult( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsInkVisible );
            Assert.False( panel.IsDrawing );
            composition.Pending.Dequeue( ).SetResult( );
            EditingTestHost.Pump( );
            Assert.True( panel.IsDrawing );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void DrawAndEngineOwnershipWaitForCurrentGeometryAndComposition( )
    {
        using var host = new DisplayTestHost( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        Assert.False( host.Displays.HasInput );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        Assert.Single( host.Composition.Pending );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Displays.HasInput );
        host.Panel.PassThrough( );
        EditingTestHost.Pump( );
        host.Session.Execute( CommandNames.PassthroughDrawToggle );
        Assert.False( host.Panel.IsDrawing );
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void WrongNativeDisplayCannotAcquireInput( )
    {
        using var host = new DisplayTestHost( );
        host.Displays.NativeId = DisplayTestHost.External.Id;
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.False( host.Displays.HasInput );
        Assert.False( host.Panel.IsDrawing );
        Assert.Empty( host.Composition.Pending );
    }

    [AvaloniaFact]
    public void FailedPresentationStaysHiddenAndAFreshDrawCanRetry( )
    {
        using var host = new DisplayTestHost( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        host.Composition.Pending.Dequeue( ).SetException( new TimeoutException( "No framework frame was presented." ) );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        host.Draw( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void ResizeAndScaleOrderingRejectsOldFramesAndWaitsForCoherence( bool scaleFirst )
    {
        using var host = new DisplayTestHost( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        var oldFrame = host.Composition.Pending.Dequeue( );
        var changed = DisplayTestHost.BuiltIn with { Bounds = new( -1200, -200, 1000, 700 ), BackingScale = 1 };
        host.Displays.Items = [changed];
        host.Panel.RefreshDisplays( );
        host.Displays.ApplyGeometry = false;
        host.Panel.ToggleDrawing( );
        var window = host.Displays.Window!;
        window.Width = DisplayTestHost.BuiltIn.LogicalSize.Width;
        window.Height = DisplayTestHost.BuiltIn.LogicalSize.Height;
        if ( scaleFirst )
        {
            window.SetRenderScaling( 1 );
        }
        else
        {
            window.Width = 1000;
            window.Height = 700;
            window.Position = changed.Bounds.Position;
        }

        oldFrame.SetResult( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        Assert.Empty( host.Composition.Pending );
        if ( scaleFirst )
        {
            window.Width = 1000;
            window.Height = 700;
            window.Position = changed.Bounds.Position;
        }
        else
        {
            window.SetRenderScaling( 1 );
        }

        EditingTestHost.Pump( );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 1000, host.Session.Target!.Width );
        Assert.Equal( 700, host.Session.Target.Height );
        Assert.Equal( 1, host.Session.Scale );
    }

    [AvaloniaFact]
    public void HideNewShowingAndDisposalRejectStaleCompositionAcknowledgements( )
    {
        using var host = new DisplayTestHost( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        var first = host.Composition.Pending.Dequeue( );
        host.Panel.HideOverlay( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        first.SetResult( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsDrawing );
        var current = host.Composition.Pending.Dequeue( );
        host.Panel.Dispose( );
        current.SetResult( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.Null( host.Session.Target );
    }

    private sealed class OpenDialogs( string path ) : IPreviewDialogs
    {
        public Task<string?> OpenDrawingAsync( Window owner ) => Task.FromResult<string?>( path );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => Task.FromResult<string?>( null );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Task.FromResult( UnsavedDecision.Discard );
    }
}
