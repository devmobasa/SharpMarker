using Avalonia.Headless.XUnit;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Interaction;
using Wayscriber.TestSupport;

namespace Wayscriber.Desktop.Tests;

public sealed class SessionVisibilityTests
{
    private const string Destination = "Destination";

    public enum Row
    {
        New = 0,
        Open = 1,
        Save = 2,
        SaveAs = 3,
        Rename = 4,
        Clear = 7,
        Home = 8
    }

    public enum Interruption
    {
        Hide,
        RemoveDisplay,
        Quit
    }

    [AvaloniaTheory]
    [InlineData( Row.New )]
    [InlineData( Row.Open )]
    [InlineData( Row.Clear )]
    [InlineData( Row.Home )]
    public async Task ReplacingADrawingRestoresInputAfterAFreshFrame( Row row )
    {
        var dialogs = new SessionFeatureTests.SessionDialogs( );
        using var host = new DisplayTestHost( dialogs: dialogs );
        await StartDrawingAsync( host, dialogs );

        await Choose( host, row );

        Assert.Equal( row == Row.Open ? 2 : 0, host.Session.Snapshot.Document.Active.Shapes.Length );
        AssertDrawResumes( host );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task FailedOpenRestoresTheOriginalDrawing( bool locked )
    {
        var dialogs = new SessionFeatureTests.SessionDialogs( );
        using var host = new DisplayTestHost( dialogs: dialogs, files: FastLocks.Operations );
        await StartDrawingAsync( host, dialogs );
        if ( !locked )
        {
            File.Delete( dialogs.OpenPath! );
        }

        using var lease = locked ? NativeFiles.TryLock( dialogs.OpenPath + PathNames.Lock ) : null;
        Assert.Equal( locked, lease is not null );

        await Choose( host, Row.Open );

        Assert.Single( host.Session.Snapshot.Document.Active.Shapes );
        Assert.Equal( dialogs.SavePath, (( IPreviewRecoveryHost ) host.Panel).DrawingPath );
        AssertDrawResumes( host );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaFact]
    public async Task CancelingThePickerRestoresDrawingInput( )
    {
        var dialogs = new SessionFeatureTests.SessionDialogs( );
        using var host = new DisplayTestHost( dialogs: dialogs );
        await StartDrawingAsync( host, dialogs );
        dialogs.OpenPath = null;

        await Choose( host, Row.Open );

        Assert.Single( host.Session.Snapshot.Document.Active.Shapes );
        AssertDrawResumes( host );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( Row.SaveAs )]
    [InlineData( Row.Rename )]
    public async Task ChangingTheFileNameKeepsDrawActive( Row row )
    {
        var dialogs = new SessionFeatureTests.SessionDialogs( );
        using var host = new DisplayTestHost( dialogs: dialogs );
        await StartDrawingAsync( host, dialogs );

        await Choose( host, row );

        Assert.Contains( Destination, host.Panel.DrawingStatus, StringComparison.Ordinal );
        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Displays.HasInput );
        await host.Panel.CloseRecoveryAsync( );
    }

    [AvaloniaTheory]
    [InlineData( Interruption.Hide )]
    [InlineData( Interruption.RemoveDisplay )]
    [InlineData( Interruption.Quit )]
    public async Task InterruptedOpenNeverRevealsTheOverlay( Interruption interruption )
    {
        var dialogs = new SessionFeatureTests.SessionDialogs( );
        using var host = new DisplayTestHost( dialogs: dialogs );
        await StartDrawingAsync( host, dialogs );

        var opening = Choose( host, Row.Open );
        Assert.True( (( IPreviewRecoveryHost ) host.Panel).Busy );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );

        var revealed = false;
        host.Panel.StateChanged += ( ) => revealed |= host.Panel.IsInkVisible;

        switch ( interruption )
        {
            case Interruption.Hide:
                host.Panel.HideOverlay( );

                break;
            case Interruption.RemoveDisplay:
                host.Displays.Items = [DisplayTestHost.External];
                host.Panel.RefreshDisplays( );

                break;
            case Interruption.Quit:
                await host.Panel.RequestQuitAsync( );

                break;
        }

        await opening;
        EditingTestHost.Pump( );

        Assert.False( revealed );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( interruption == Interruption.Quit, (( IPreviewRecoveryHost ) host.Panel).Quitting );
        if ( interruption != Interruption.Quit )
        {
            await host.Panel.CloseRecoveryAsync( );
        }
    }

    [AvaloniaFact]
    public async Task QueuedQuitCompletesSilentlyAfterFailedOpen( )
    {
        var dialogs = new SessionFeatureTests.SessionDialogs { Decision = UnsavedDecision.Discard };
        using var host = new DisplayTestHost( dialogs: dialogs );
        await StartDrawingAsync( host, dialogs );
        host.Session.AddTestScene( );
        File.Delete( dialogs.OpenPath! );

        var opening = Choose( host, Row.Open );
        Assert.True( (( IPreviewRecoveryHost ) host.Panel).Busy );
        await host.Panel.RequestQuitAsync( );
        await opening;

        Assert.True( (( IPreviewRecoveryHost ) host.Panel).Quitting );
        Assert.True( File.Exists( dialogs.SavePath! ) );
    }

    private static async Task StartDrawingAsync( DisplayTestHost host, SessionFeatureTests.SessionDialogs dialogs )
    {
        var profile = AppPaths.ForProfile( host.ProfileDirectory );
        new OnboardingStore( profile.Onboarding ).Load( existingProfile: true );
        dialogs.SavePath = Path.Combine( host.ProfileDirectory, "Original.wayscriber" );
        dialogs.OpenPath = Path.Combine( host.ProfileDirectory, "Other.wayscriber" );

        await host.Panel.InitializeRecoveryAsync( );
        host.Session.AddTestScene( );
        await host.Panel.SaveDrawingAsync( );
        Assert.False( host.Session.HasChanges );

        using var other = new PreviewSession( );
        other.AddTestScene( );
        other.AddTestScene( );
        SavedDrawings.Save( dialogs.OpenPath, other.Snapshot );

        host.Draw( );
        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Displays.HasInput );
    }

    private static Task Choose( DisplayTestHost host, Row row )
    {
        var session = host.Session;
        var previous = host.Panel.SessionWork;
        session.Execute( CommandNames.OpenSessionPanel );
        SelectRow( session, Row.New, row );

        Assert.NotSame( previous, host.Panel.SessionWork );

        return host.Panel.SessionWork;
    }

    private static void SelectRow( PreviewSession session, Row current, Row row )
    {
        var distance = ( int ) row - ( int ) current;
        for ( var index = 0; index < Math.Abs( distance ); index++ )
        {
            Press( distance < 0 ? KeyCode.ArrowUp : KeyCode.ArrowDown );
        }

        Press( KeyCode.Enter );
        if ( row is Row.New or Row.SaveAs or Row.Rename )
        {
            session.Handle( new TextCommit( session.Now, Destination, 0, 0 ) );
            Press( KeyCode.Enter );
        }

        void Press( KeyCode key ) => session.Handle( new KeyEvent( session.Now, key, "", true, false, Modifiers.None ) );
    }

    private static void AssertDrawResumes( DisplayTestHost host )
    {
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsInkVisible );
        Assert.False( host.Panel.IsDrawing );
        Assert.False( host.Displays.HasInput );

        host.Complete( );

        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Displays.HasInput );
    }
}
