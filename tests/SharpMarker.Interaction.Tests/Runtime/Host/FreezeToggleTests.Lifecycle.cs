using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FreezeToggleTests
{
    [Theory]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.ZoomIn )]
    [InlineData( "redaction" )]
    public void APressDuringAnyFreezeCaptureIsIgnored( string source )
    {
        var s = Scenario.Start( );
        if ( source == "redaction" )
        {
            s
                .Command( CommandNames.EnterRedactionMode )
                .Command( CommandNames.RedactionPixelate )
                .Press( 100, 200 )
                .Move( 180, 260 )
                .Release( );
        }
        else
        {
            s.Command( source );
        }

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Key( TestKeys.CtrlShiftF );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Effects.OfType<CancelOperation>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
    }

    [Theory]
    [InlineData( "failure" )]
    [InlineData( "timeout" )]
    [InlineData( "unverified" )]
    [InlineData( "escape" )]
    [InlineData( "escape-selection" )]
    [InlineData( "scene" )]
    [InlineData( "hide" )]
    public void AFreezeThatDoesNotFinishStaysLiveAndRejectsLatePixels( string how )
    {
        var s = Scenario.Start( );
        if ( how == "escape-selection" )
        {
            s
                .Press( 100, 200 )
                .Move( 180, 260 )
                .Release( )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );

            Assert.Single( s.App.State.Selection );
        }

        s.Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        switch ( how )
        {
            case "failure":
                s.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "Capture permission denied" ) );
                Assert.Equal( "Capture permission denied", s.App.State.Notices.Text );

                break;
            case "timeout":
                s.Advance( 5000 );
                Assert.Contains( "timed out", s.App.State.Notices.Text, StringComparison.Ordinal );

                break;
            case "unverified":
                s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, false ), new byte[] { 1 } ) );
                Assert.Equal( "Freeze screen requires a verified capture of this output; the screen stays live", s.App.State.Notices.Text );

                break;
            case "escape":
                s.Key( TestKeys.Escape );
                Assert.Empty( s.Effects.OfType<Exit>( ) );

                break;
            case "escape-selection":
                s.Key( TestKeys.Escape );
                Assert.Single( s.App.State.Selection );
                Assert.Contains( s.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == capture.Operation );

                break;
            case "scene":
                s.Command( CommandNames.NewScene );

                break;
            default:
                s.Effects.AddRange( s.App.Suspend( )
                    .Effects );

                break;
        }

        s.Complete( capture, new FrozenCaptured( capture.Scene, new( Pixels, true ), new byte[] { 1 } ) );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Effects.OfType<InstallFrozenAsset>( ) );
        s.Effects.Clear( );
        s.Command( CommandNames.ToggleFreeze );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( "board", RefusalReason.NotTransparent, "Only on the live desktop" )]
    [InlineData( "image", RefusalReason.NotTransparent, "Only on the live desktop" )]
    [InlineData( "disabled", RefusalReason.CaptureDisabled, "Capture is disabled in config." )]
    public void UnavailableCommandsExplainWhyAndCannotCapture( string mode, RefusalReason reason, string text )
    {
        var session = Session.Create( );
        if ( mode == "image" )
        {
            session = ImageSceneEdits.Import( session, new( Pixels, "image/png", 100, 100, 10 ), "Image", KindCatalog.Create( ) ).Value;
        }

        var s = Scenario.Start( new AppConfig { Capture = new( ) { Enabled = mode != "disabled" } }, session );
        if ( mode == "board" )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }

        Assert.Equal( new( reason, text ), s.App.Availability( CommandNames.ToggleFreeze ) );
        s.Key( TestKeys.CtrlShiftF );
        Assert.Equal( text, s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Fact]
    public void TheCatalogExposesTheToggleAndAllowsRebindingWithoutDefaultConflicts( )
    {
        var catalog = new CommandCatalog( new( ), UiText.English.Commands, UiText.English.Drag );
        var command = catalog.Get( CommandNames.ToggleFreeze );
        Assert.Equal( new CommandId( "zoom.toggle-freeze" ), command.Id );
        Assert.Equal( "Freeze screen", command.Label );
        Assert.True( command.Specification.Bindable );
        Assert.Equal( CommandVisibility.Menu | CommandVisibility.Palette | CommandVisibility.Help, command.Specification.Exposure );
        Assert.Contains( command, catalog.Search( "freeze screen" ) );
        Assert.Contains( command, catalog.Help( ) );
        Assert.Equal( command, Assert.Single( catalog.Matches( new( 0, KeyCode.F, "", true, false, Modifiers.Ctrl | Modifiers.Shift ) ) ) );
        Assert.Empty( catalog.BindingIssues );

        var s = Scenario.Start( new AppConfig { Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( command.Id, ["Ctrl+G"] ) } );
        s.Key( TestKeys.CtrlShiftF );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        s.Key( "Ctrl+G" );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
    }

    private static Scenario Frozen( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        Freeze( s );

        return s;
    }

    private static DisplayNode ZoomRow( Scenario s )
    {
        s
            .Press( 300, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var zoom = Assert.Single( s.App.Build( ), node => node.Payload is WidgetVisual { Opens: true, Label: "Zoom" } ).Bounds.Center;

        s
            .Press( zoom.X, zoom.Y )
            .Release( );

        return Assert
            .Single( s.App.Build( ), node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Freeze screen" or "Go live" } );
    }

    private static void Freeze( Scenario s )
    {
        s.Command( CommandNames.ToggleFreeze );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Move( 300, 400 ).Advance( 9000 );
    }
}
