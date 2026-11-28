using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecycleTests
{
    [AvaloniaTheory]
    [InlineData( "MachineSleep", "MachineWake" )]
    [InlineData( "DisplaysSleep", "DisplaysWake" )]
    [InlineData( "SessionInactive", "SessionActive" )]
    public void DuplicateSuspensionAndWakeKeepInkHiddenUntilExplicitDraw( string sleep, string wake )
    {
        using var host = new LifecycleTestHost( );
        var before = host.Session.Snapshot;
        BeginRectangle( host.Session );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( sleep ) );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( sleep ) );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Session.Controller.HasGesture );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );

        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( wake ) );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( wake ) );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void OverlappingSuspensionsMustAllEndBeforeDrawCanResume( )
    {
        using var host = new LifecycleTestHost( );
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        host.Source.Send( PreviewLifecycleSignal.SessionInactive );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        host.Source.Send( PreviewLifecycleSignal.SessionActive );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
    }

    [AvaloniaFact]
    public void SelectedDisplayInvalidationHidesAndFocusOrSpaceCannotRevealIt( )
    {
        using var host = new SpaceTestHost( );
        var before = host.Session.Snapshot;
        BeginRectangle( host.Session );
        host.LoseSelectedDisplay( );
        host.Notifications.Publish!( PreviewLifecycleSignal.SpaceChanged );
        host.Notifications.Publish!( PreviewLifecycleSignal.FocusLost );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Session.Controller.HasGesture );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
    }

    [AvaloniaTheory]
    [InlineData( "SpaceChanged" )]
    [InlineData( "FocusLost" )]
    public void ContactLossPreservesDrawAndTypedDraftWithoutActivationOrHistory( string signal )
    {
        using var host = new LifecycleTestHost( );
        host.Session.Execute( CommandNames.ToggleWhiteboard );
        BeginText( host.Session );
        var before = host.Session.Snapshot;
        var changes = 0;
        host.Panel.StateChanged += ( ) => changes++;
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( signal ) );
        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( signal ) );
        EditingTestHost.Pump( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( "typed", host.Session.Controller.Router.TextInput!.Text );
        Assert.DoesNotContain( host.Session.Controller.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
        Assert.Equal( 0, changes );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void SpacePreservesHiddenAndPassThroughAndCannotOverrideSleep( bool passThrough )
    {
        using var host = new LifecycleTestHost( );
        if ( passThrough )
        {
            host.Panel.PassThrough( );
            EditingTestHost.Pump( );
        }
        else
        {
            host.Panel.HideOverlay( );
        }

        host.Source.Send( PreviewLifecycleSignal.SpaceChanged );
        EditingTestHost.Pump( );
        Assert.Equal( passThrough, host.Panel.IsInkVisible );
        Assert.False( host.Panel.IsDrawing );
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        host.Source.Send( PreviewLifecycleSignal.SpaceChanged );
        host.Source.Send( PreviewLifecycleSignal.FocusLost );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
    }

    [AvaloniaFact]
    public void SuspensionCommitsTypedTextExactlyOnceAndDropsPreedit( )
    {
        using var host = new LifecycleTestHost( );
        BeginText( host.Session );
        var before = host.Session.Snapshot.Histories[host.Session.Snapshot.Document.ActiveScene].Undo.Length;
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        host.Source.Send( PreviewLifecycleSignal.DisplaysSleep );
        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        EditingTestHost.Pump( );
        var text = Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) );
        Assert.Equal( "typed", text.Text );
        Assert.Equal( before + 1, host.Session.Snapshot.Histories[host.Session.Snapshot.Document.ActiveScene].Undo.Length );
        host.Session.Execute( CommandNames.Undo );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) );
    }

    [AvaloniaFact]
    public async Task SignalsPostToTheOwnerAndQueuedCallbacksAfterDisposalAreInert( )
    {
        using var host = new LifecycleTestHost( );
        await Task.Run( ( ) => host.Source.Send( PreviewLifecycleSignal.MachineSleep ) );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        host.Source.Send( PreviewLifecycleSignal.SpaceChanged );
        host.Panel.Dispose( );
        Assert.Equal( 0, host.Source.Subscribers );
        Assert.Equal( 1, host.Source.Disposals );
        host.Source.Send( PreviewLifecycleSignal.SessionActive );
        EditingTestHost.Pump( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        host.Panel.HideOverlay( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Null( host.Session.Target );
    }

    [AvaloniaFact]
    public void RetainedControlCallbacksAfterDisposalCannotChangeTheSession( )
    {
        using var host = new LifecycleTestHost( );
        var pen = host.Panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( button => button.Content as string == "Text" );
        var before = host.Session.Snapshot;
        host.Panel.Dispose( );
        pen.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Equal( before.Tools, host.Session.Snapshot.Tools );
        Assert.False( host.Panel.IsInkVisible );
    }

    [AvaloniaFact]
    public void SuspensionInsideAModeChangeCannotBeUndoneByItsSynchronousEngineEcho( )
    {
        using var host = new LifecycleTestHost( );
        BeginText( host.Session );
        var suspended = false;
        host.Session.DrawingChanged += ( ) =>
        {
            if ( !suspended )
            {
                suspended = true;
                host.Source.Send( PreviewLifecycleSignal.MachineSleep );
                host.Source.Send( PreviewLifecycleSignal.MachineWake );
                EditingTestHost.Pump( );
            }
        };

        host.Panel.PassThrough( );

        EditingTestHost.Pump( );
        Assert.True( suspended );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( "typed", Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) ).Text );
    }

    internal static void BeginText( PreviewSession session )
    {
        session.Execute( CommandNames.EnterTextMode );
        session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
        session.Handle( new TextCommit( session.Now, "typed", 0, 0 ) );
        session.Handle( new TextPreedit( session.Now, "未確定", 3, 3 ) );
    }

    private static void BeginRectangle( PreviewSession session )
    {
        session.Execute( CommandNames.EnterRectangleMode );
        session.Handle( new PointerButton( session.Now, new( 400, 350 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 500, 450 ), PointerButtons.Left, Modifiers.None ) );
    }
}

internal sealed class LifecycleSource : IPreviewLifecycleSource
{
    private Action<PreviewLifecycleSignal>? _changed;

    internal int Subscribers { get; private set; }

    internal int Disposals { get; private set; }

    public event Action<PreviewLifecycleSignal> Changed
    {
        add
        {
            _changed += value;
            Subscribers++;
        }
        remove
        {
            _changed -= value;
            Subscribers--;
        }
    }

    internal void Send( PreviewLifecycleSignal signal ) => _changed?.Invoke( signal );

    public void Dispose( ) => Disposals++;
}

internal sealed class LifecycleTestHost : IDisposable
{
    private readonly PreviewTemporaryDirectory _directory = new( );

    internal LifecycleTestHost( IPreviewDialogs? dialogs = null, TimeProvider? time = null )
    {
        Session = new( time );
        Panel = PanelTestFactory.Create( true, ( ) => { }, Session, dialogs, SettingsPath, Source );
        Panel.Show( );
        EditingTestHost.Pump( );
    }

    internal PreviewSession Session { get; }

    internal LifecycleSource Source { get; } = new( );

    internal PreviewPanel Panel { get; }

    internal string SettingsPath => _directory.File( "settings.json" );

    internal string File( string name ) => _directory.File( name );

    public void Dispose( )
    {
        Panel.Dispose( );
        Panel.Close( );
        _directory.Dispose( );
    }
}
