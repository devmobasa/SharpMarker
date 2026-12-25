using Avalonia.Headless.XUnit;
using SharpMarker.Domain;

namespace SharpMarker.Desktop.Tests;

public sealed class WorkspaceLifecycleTests
{
    [AvaloniaTheory]
    [InlineData( "MachineWake" )]
    [InlineData( "DisplaysWake" )]
    [InlineData( "SessionActive" )]
    public void AvailabilityWithoutAnObservedSuspensionStillRefreshesHiddenDisplayChoices( string available )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var source = new LifecycleSource( );
        var displays = new FakeDisplays( );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: true ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            services: new PreviewPanelServices { Lifecycle = source, Displays = displays, Composition = new ImmediateComposition( ) } );

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            panel.HideOverlay( );
            displays.Items = [DisplayTestHost.External];
            source.Send( Enum.Parse<PreviewLifecycleSignal>( available ) );
            EditingTestHost.Pump( );
            Assert.Equal( DisplayTestHost.External.Id, panel.SelectedDisplay!.Id );
            Assert.False( panel.IsInkVisible );
            Assert.False( displays.HasInput );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( "MachineSleep", "MachineWake" )]
    [InlineData( "DisplaysSleep", "DisplaysWake" )]
    [InlineData( "SessionInactive", "SessionActive" )]
    public void AvailabilityRefreshesDisplaysOnTheOwnerAndKeepsCommittedTextHidden( string unavailable, string available )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var source = new LifecycleSource( );
        var displays = new FakeDisplays( );
        var session = new PreviewSession( );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: true ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            session, new PreviewPanelServices { Lifecycle = source, Displays = displays, Composition = new ImmediateComposition( ) } );

        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            PreviewTestSteps.BeginText( session );
            source.Send( Enum.Parse<PreviewLifecycleSignal>( unavailable ) );
            EditingTestHost.Pump( );
            Assert.False( panel.IsInkVisible );
            Assert.Equal( "typed", Assert.Single( session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) ).Text );

            var reads = displays.Reads;
            displays.Items = [DisplayTestHost.External];
            source.Send( Enum.Parse<PreviewLifecycleSignal>( available ) );
            Assert.Equal( reads, displays.Reads );
            EditingTestHost.Pump( );
            Assert.True( displays.Reads > reads );
            Assert.Equal( DisplayTestHost.External.Id, panel.SelectedDisplay!.Id );
            Assert.False( panel.IsInkVisible );
            Assert.False( displays.HasInput );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }
}
