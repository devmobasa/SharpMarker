using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Tray;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    public static IEnumerable<object[]> HiddenCompanionActivations( ) =>
        from command in new[] { "open_configurator", "open_about" }
        from activation in new[] { "show", "toggle", "passthrough", "queued-show" }
        select new object[] { command, activation };

    [Theory]
    [MemberData( nameof( HiddenCompanionActivations ) )]
    [SupportedOSPlatform( "linux" )]
    public void ActivationCannotCoverACompanionOpenedWhileHidden( string command, string activation )
    {
        using var companion =
            new StandInTool( "printf '{\"event\":\"ready\"}\\n'\ntouch \"$0.ready\"\n" + "while [ ! -e \"$0.close\" ]; do sleep .05; done\nexit 0\n",
                "wayscriber-configurator" );

        using var daemon = new Daemon( companionDirectory: companion.Folder );
        if ( activation == "queued-show" )
        {
            daemon.Handle( new ShowRequested( ) );
        }

        daemon.Handle( new TrayRequested( new( command ) ) );
        daemon.DrainUntil( ( ) => File.Exists( companion.Path + ".ready" ) );
        var slot = command == CommandNames.OpenAbout ? OperationSlot.About : OperationSlot.Configurator;
        Assert.True( daemon.Controller.State.Operations.IsBusy( slot ) );
        if ( activation != "queued-show" )
        {
            daemon.Handle( activation switch
            {
                "show" => new ShowRequested( ),
                "toggle" => new ToggleRequested( TimeProvider.System.GetTimestamp( ) ),
                _ => new PassthroughRequested( )
            } );
        }

        daemon.ApplyLifecycle( );

        Assert.Null( daemon.Overlay );
        Assert.True( daemon.Controller.State.Operations.IsBusy( slot ) );
        File.WriteAllText( companion.Path + ".close", "" );
        daemon.DrainUntil( ( ) => !daemon.Controller.State.Operations.IsBusy( slot ) );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        Assert.NotNull( daemon.Overlay );
        Assert.False( daemon.Controller.Passthrough );
    }

    [Fact]
    public async Task SwitchingFromAHiddenZoomedBoardToTransparentStartsNoCapture( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await Task.Run( ( ) => FakePortal.StartAsync( bus.Address, FakeBehavior.RespondAfterReply( 1 ) ),
            TestContext.Current.CancellationToken );

        var previousBus = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
        try
        {
            using var daemon = new Daemon( );
            daemon.ShowThroughApplication( );
            daemon.PumpUntilShown( );
            daemon.Controller.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
            Assert.DoesNotContain( daemon.Controller.Execute( CommandNames.ZoomIn )
                .Effects, effect => effect is CaptureBackground );

            daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
            daemon.ApplyLifecycle( );
            Assert.Null( daemon.Overlay );
            Assert.True( daemon.Controller.State.Viewport.Zoom > 1 );

            daemon.Handle( new TrayRequested( new( "switch_board", BoardId.Overlay ) ) );

            Assert.Equal( BoardId.Overlay, daemon.Controller.State.Session.Document.ActiveBoard.Id );
            Assert.False( daemon.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
            Assert.Equal( 1, daemon.Controller.State.Viewport.Zoom );
            Assert.False( portal.Call.IsCompleted );
            Assert.Null( daemon.Overlay );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", previousBus );
        }
    }

    [Theory]
    [InlineData( "whiteboard" )]
    [InlineData( "missing" )]
    public void UnchangedOrMissingHiddenBoardChoicesPreserveZoom( string target )
    {
        using var daemon = new Daemon( );
        daemon.Controller.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
        daemon.Controller.Execute( CommandNames.ZoomIn );
        var viewport = daemon.Controller.State.Viewport;
        var document = daemon.Controller.State.Session.Document;

        daemon.Handle( new TrayRequested( new( "switch_board", new BoardId( target ) ) ) );

        Assert.Same( document, daemon.Controller.State.Session.Document );
        Assert.Equal( viewport, daemon.Controller.State.Viewport );
        Assert.Null( daemon.Overlay );
    }

    [Theory]
    [InlineData( OperationSlot.BackgroundDecode )]
    [InlineData( OperationSlot.ObjectDecode )]
    public void BackgroundDecodingLeavesTrayActionsAvailable( OperationSlot slot )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var controller = daemon.Controller;
        var asset = new AssetId( new string( 'a', 64 ) );
        var request = slot == OperationSlot.BackgroundDecode ? controller.DecodeBackground( asset ) : controller.DecodeObject( asset );
        Assert.NotEmpty( request.Effects );
        Assert.True( controller.State.Operations.IsBusy( slot ) );
        var menu = new TrayMenuModel( );
        var snapshot = menu.Capture( controller, shown: true, TrayText.English );
        Assert.All( snapshot.All.Where( item => item is { Id: 1 or 4 or 5 or 6 } or { Radio: true } ), item => Assert.True( item.Enabled ) );

        daemon.Handle( new TrayRequested( new( "switch_board", BoardId.Whiteboard ) ) );
        Assert.Equal( BoardId.Whiteboard, controller.State.Session.Document.ActiveBoard.Id );
        daemon.Handle( new TrayRequested( new( "toggle" ) ) );
        Assert.Equal( DaemonAction.Hide, daemon.QueuedAction );
    }

    public static IEnumerable<object[]> TrayInteractions( ) =>
        from interaction in new[] { "stroke", "move", "resize", "bend", "text", "composition", "menu", "picker", "palette", "boards", "operation" }
        from command in new[] { "toggle", "toggle_passthrough", "toggle_freeze", "switch_board", "open_configurator", "open_about" }
        select new object[] { interaction, command };

    [Theory]
    [MemberData( nameof( TrayInteractions ) )]
    public void TrayCommandsRefuseWithoutChangingOrRetiringActiveInteractions( string interaction, string command )
    {
        using var daemon = new Daemon( );
        var s = TrayScenario( interaction );
        using var tray = daemon.DesktopOver( s.App );
        var document = s.Session.Document;
        var capture = s.App.Router.Captured;
        var text = s.App.Router.TextInput;
        var preview = s.App.State.Preview;
        var surfaces = s.App.State.Surfaces.Items.ToArray( );
        var viewport = s.App.State.Viewport;
        var snapshot = new TrayMenuModel( ).Capture( s.App, shown: true, TrayText.English );
        Assert.All( snapshot.All.Where( item => item is { Action: not null, Id: not 7 } ), item => Assert.False( item.Enabled ) );

        Assert.True( tray.TryHandle( new TrayRequested( new( command, command == CommandNames.SwitchBoard ? BoardId.Whiteboard : null ) ) ) );

        Assert.Same( document, s.Session.Document );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( text, s.App.Router.TextInput );
        Assert.Equivalent( preview, s.App.State.Preview, strict: true );
        Assert.Equal( surfaces, s.App.State.Surfaces.Items );
        Assert.Equal( viewport, s.App.State.Viewport );
        Assert.Equal( DaemonAction.None, daemon.QueuedAction );
        Assert.False( s.App.Passthrough );
        Assert.Equal( "Finish the current interaction before using the tray", s.App.State.Notices.Text );
        if ( interaction is "stroke" or "move" or "resize" or "bend" )
        {
            s
                .Move( 450, 450 )
                .Release( );

            Assert.Null( s.App.Router.Captured );
            Assert.NotSame( document, s.Session.Document );
        }
        else if ( interaction is "text" or "composition" )
        {
            s
                .Send( new TextPreedit( 0, "", 0, 0 ) )
                .Text( " kept" )
                .Key( TestKeys.Enter );

            Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: "draft kept" } );
        }
    }

    [Fact]
    public void TrayBoardSwitchWhileHiddenShowsTheOverlayAndQuitUsesTheNormalStopPathDuringTyping( )
    {
        using var daemon = new Daemon( );
        daemon.Handle( new TrayRequested( new( "switch_board", BoardId.Whiteboard ) ) );
        Assert.Equal( BoardId.Whiteboard, daemon.Controller.State.Session.Document.ActiveBoard.Id );
        Assert.Null( daemon.Overlay );
        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
        var s = TrayScenario( "text" );
        daemon.Field( "_controller", s.App );
        daemon.Handle( new TrayRequested( new( "stop" ) ) );
        Assert.True( daemon.Showing.Stopped );
        Assert.NotNull( s.App.Router.TextInput );
        s.App.PrepareShutdown( );
        Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: "draft" } );
    }

    [Fact]
    public void TrayRequestsQueuedAfterQuitCannotChangeTheSessionOrStartWork( )
    {
        using var daemon = new Daemon( );
        var before = daemon.Controller.State.Session;
        daemon.Handle( new TrayRequested( new( "stop" ) ) );
        foreach ( var command in new[] { "switch_board", "toggle", "toggle_passthrough", "toggle_freeze", "open_configurator", "open_about" } )
        {
            daemon.Handle( new TrayRequested( new( command, command == CommandNames.SwitchBoard ? BoardId.Whiteboard : null ) ) );
        }

        Assert.Same( before, daemon.Controller.State.Session );
        Assert.DoesNotContain( daemon.Controller.State.Surfaces.Items, surface => surface.Traits.HasFlag( SurfaceTraits.Modal ) );
        Assert.Equal( DaemonAction.None, daemon.QueuedAction );
    }

    [Fact]
    public void ABoardChosenInTheTrayIsSavedEvenBeforeTheOverlayIsShown( )
    {
        using var daemon = new Daemon( save: true );
        daemon.Handle( new TrayRequested( new( "switch_board", BoardId.Whiteboard ) ) );
        Assert.Null( daemon.Overlay );
        daemon.Handle( new TrayRequested( new( "stop" ) ) );

        Assert.Equal( 0, daemon.RunLoop( ) );

        var path = (( SessionPersistence ) daemon.Field( "_persistence" )!).ActivePath;
        Assert.True( File.Exists( path ), "A deliberate board choice must be saved even when no overlay was mapped." );
        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value!;

        Assert.Equal( BoardId.Whiteboard, saved.Session.Document.ActiveBoard.Id );
    }

    [Theory]
    [InlineData( "blackboard", "blackboard" )]
    [InlineData( "overlay", "overlay" )]
    [InlineData( "absent", "whiteboard" )]
    public void AnAcceptedTrayBoardChoiceSupersedesThePendingStartupMode( string requested, string expected )
    {
        using var daemon = new Daemon( mode: "whiteboard" );
        daemon.Controller.Execute( CommandNames.SwitchBoard, BoardId.Overlay );
        daemon.Handle( new TrayRequested( new( "switch_board", new BoardId( requested ) ) ) );

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        Assert.Equal( new BoardId( expected ), daemon.Controller.State.Session.Document.ActiveBoard.Id );
    }

    [Fact]
    public void MenuReflectsVisibilityBoardAndFrozenStateAndBoardIdsSurviveReordering( )
    {
        var s = Scenario.Start( );
        var menu = new TrayMenuModel( );
        var hidden = menu.Capture( s.App, shown: false, TrayText.English );
        Assert.Equal( TrayIconState.Hidden, hidden.State );
        Assert.Contains( "Transparent · Page 1/1", hidden.Description, StringComparison.Ordinal );
        Assert.False( hidden.Items.Single( item => item.Id == 3 )
            .Enabled );

        Assert.Equal( "Show overlay", hidden.Items.Single( item => item.Id == 1 ).Label );
        Assert.Equal( "Hide overlay", menu
            .Capture( s.App, shown: true, TrayText.English )
            .Items.Single( item => item.Id == 1 ).Label );

        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 400 )
            .Release( )
            .Text( "draft" );

        Assert.False( menu
            .Capture( s.App, shown: true, TrayText.English )
            .Items.Single( item => item.Id == 1 ).Enabled );

        s.Key( TestKeys.Enter );
        Assert.True( menu
            .Capture( s.App, shown: true, TrayText.English )
            .Items.Single( item => item.Id == 1 ).Enabled );

        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( TrayIconState.Passthrough, menu.Capture( s.App, shown: true, TrayText.English )
            .State );

        s
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.ToggleFreeze );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

        var frozen = menu.Capture( s.App, shown: true, TrayText.English );
        Assert.Equal( TrayIconState.Frozen, frozen.State );
        Assert.Equal( "Go live", frozen.Items.Single( item => item.Id == 3 )
            .Label );

        s.Command( CommandNames.ToggleFreeze );
        Assert.Equal( TrayIconState.Shown, menu.Capture( s.App, shown: true, TrayText.English )
            .State );

        var before = BoardItems( menu.Capture( s.App, shown: false, TrayText.English ) );
        s.Command( CommandNames.PinBoard, BoardId.Blackboard );
        var after = BoardItems( menu.Capture( s.App, shown: false, TrayText.English ) );
        Assert.Equal( before.OrderBy( item => item.Id ), after.OrderBy( item => item.Id ) );
    }

    [Theory]
    [InlineData( "<b>Demo</b>", "&lt;b&gt;Demo&lt;/b&gt;" )]
    [InlineData( "left < right", "left &lt; right" )]
    [InlineData( "left > right", "left &gt; right" )]
    [InlineData( "A & B", "A &amp; B" )]
    [InlineData( "&amp;", "&amp;amp;" )]
    [InlineData( "\"Demo\" and 'Notes' — Δ", "\"Demo\" and 'Notes' — Δ" )]
    public void TooltipEscapesNamesAsLiteralTextWithoutChangingBoardMenuLabels( string name, string escaped )
    {
        var s = Scenario.Start( );
        var menu = new TrayMenuModel( );
        menu.Capture( s.App, shown: false, TrayText.English );
        s
            .Command( CommandNames.RenameBoard, $"Board {name}" )
            .Command( CommandNames.RenameScene, $"Page {name}" )
            .Advance( 1000 );

        var snapshot = menu.Capture( s.App, shown: false, TrayText.English );

        Assert.Equal( $"Hidden · Board {escaped} · Page 1/1 · Page {escaped}", snapshot.Description );
        var boards = BoardItems( snapshot );
        Assert.Equal( $"Board {name}", boards.Single( item => item.Checked == true )
            .Label );
    }

    [Fact]
    public void NoTrayIsADaemonOnlyLaunchOverrideThatDoesNotAlterTheConfiguration( )
    {
        var options = LaunchOptions.Parse( ["--daemon", "--no-tray"] );
        Assert.True( options.NoTray );
        Assert.True( options.HasRuntimeOverrides );
        Assert.True( options.ForRuntime( new( ) )
            .Daemon.Tray );

        foreach ( var arguments in new[]
                 {
                     new[] { "--no-tray" }, ["--active", "--no-tray"], ["--toggle", "--no-tray"], ["--daemon", "--no-tray", "--no-tray"],
                     ["--daemon", "--no-tray=false"]
                 } )
        {
            Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );
        }
    }

    private static Scenario TrayScenario( string interaction )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) );
        if ( interaction is "move" or "resize" or "bend" )
        {
            s.Command( CommandNames.ArrowStyleCurved );
            s
                .Command( interaction == "bend" ? "enter_arrow_mode" : "enter_rectangle_mode" )
                .Press( 300, 400 )
                .Move( 500, 450 )
                .Release( );

            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );

            var owner = interaction switch
            {
                "resize" => "selection:se",
                "bend" => "selection:bend",
                _ => ""
            };

            var point = owner.Length == 0
                ? new Point2( 350, 400 )
                : Assert.Single( s.App.Build( ), node => node.Key.Owner == owner ).Bounds.Center;

            s
                .Press( point.X, point.Y )
                .Move( point.X + 35, point.Y + 25 );

            if ( interaction == "move" )
            {
                Assert.Equal( new Point2( 335, 425 ), s.App.State.Preview!.Shapes[0].Placement.Origin );
            }
        }
        else if ( interaction == "stroke" )
        {
            s
                .Press( 300, 400 )
                .Move( 350, 430 );
        }
        else if ( interaction is "text" or "composition" )
        {
            s
                .Command( CommandNames.EnterTextMode )
                .Press( 300, 400 )
                .Release( )
                .Text( "draft" );

            if ( interaction == "composition" )
            {
                s.Send( new TextPreedit( 0, "pending", 0, 7 ) );
            }
        }
        else
        {
            switch ( interaction )
            {
                case "menu":
                    s
                        .Press( 900, 600, button: MouseButton.Right )
                        .Release( button: MouseButton.Right );

                    break;
                case "picker":
                    s.App.OpenColorPicker( );

                    break;
                case "palette":
                    s.Command( CommandNames.OpenCommandPalette );

                    break;
                case "boards":
                    s.Command( CommandNames.ToggleSceneList );

                    break;
                case "operation":
                    s.Command( CommandNames.OpenAbout );

                    break;
            }
        }

        Assert.False( TrayMenuModel.Ready( s.App ) );

        return s;
    }

    [Fact]
    public void TheBoardsSitInTheMenuBetweenDividersAndPickingOneWhileHiddenShowsIt( )
    {
        using var daemon = new Daemon( );
        var menu = new TrayMenuModel( ).Capture( daemon.Controller, shown: false, TrayText.English );
        var boards = BoardItems( menu );

        Assert.Equal( ["Transparent", "Whiteboard", "Blackboard"], boards.Select( item => item.Label ) );
        Assert.All( menu.Items.Where( item => !item.Children.IsDefaultOrEmpty ), submenu => Assert.DoesNotContain( submenu.Children, item => item.Radio ) );
        var first = menu.Items.IndexOf( boards[0] );
        Assert.True( menu.Items[first - 1].Separator );
        Assert.True( menu.Items[first + boards.Length].Separator );

        daemon.Handle( new TrayRequested( Assert.IsType<TrayAction>( boards[1].Action ) ) );

        Assert.Equal( BoardId.Whiteboard, daemon.Controller.State.Session.Document.ActiveBoard.Id );
        Assert.Equal( DaemonAction.Show, daemon.QueuedAction );
    }

    private static TrayMenuItem[] BoardItems( TraySnapshot snapshot ) =>
        [.. snapshot.Items.Where( item => item.Action?.Command == "switch_board" )];

    [Fact]
    public void TheIconTurnsToDrawingWhileDrawingTakesInputBackInPassthrough( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        var menu = new TrayMenuModel( );

        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( TrayIconState.Passthrough, menu.Capture( s.App, shown: true, TrayText.English )
            .State );

        s.Command( CommandNames.PassthroughDrawToggle );
        Assert.Equal( TrayIconState.Drawing, menu.Capture( s.App, shown: true, TrayText.English )
            .State );

        s.Command( CommandNames.PassthroughDrawToggle );
        Assert.Equal( TrayIconState.Passthrough, menu.Capture( s.App, shown: true, TrayText.English )
            .State );
    }
}
