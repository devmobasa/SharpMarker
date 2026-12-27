using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

/// <summary>
/// Passthrough lets input reach the desktop while the drawings stay: the overlay takes input on its chip alone, whose × ends it, and the
/// chrome that could not be used meanwhile is hidden.
/// </summary>
public sealed class PassthroughTests
{
    [Fact]
    public void F6PassesInputThroughExceptOnTheChipWhoseCloseEndsIt( )
    {
        var s = Supported( )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( );

        Assert.Null( s.App.InputArea );

        s.PressDefaultKey( CommandNames.TogglePassthrough, "F6" );

        Assert.True( s.App.Passthrough );
        var chip = Assert.IsType<Rect2>( s.App.InputArea );
        Assert.Equal( chip, s
            .App.Build( )
            .Single( node => node.Key.Owner == "passthrough-chip" )
            .Bounds );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "passthrough-chip:draw" );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) );
        Assert.Equal( "Passthrough · input reaches the desktop until Draw", s.App.State.Notices.Text );

        // The drawings stay on screen.
        Assert.Single( s.Scene.Shapes );

        Click( s, "close" );

        Assert.False( s.App.Passthrough );
        Assert.Null( s.App.InputArea );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "passthrough-chip", StringComparison.Ordinal ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ToolbarPen );
        Assert.Equal( "Passthrough off", s.App.State.Notices.Text );
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void PassthroughEndsTheLaserTheSelectionAndTextEntry( )
    {
        var s = Supported( )
            .Move( 300, 300 )
            .Command( CommandNames.ToggleLaserPointer );

        Assert.Contains( s.App.Build( ), node => node.Payload is PresentationVisual { Kind: PresentationKind.Laser } );

        s.Command( CommandNames.TogglePassthrough );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PresentationVisual );

        var t = Supported( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "kept" );

        t.Command( CommandNames.TogglePassthrough );

        Assert.True( t.App.Passthrough );
        Assert.Null( t.App.Router.TextInput );
        Assert.Contains( t.Scene.Shapes, shape => shape is TextShape { Text: "kept" } );
    }

    [Theory]
    [InlineData( "unsupported", "Passthrough needs a layer-shell compositor" )]
    [InlineData( "board", "Passthrough needs the live desktop" )]
    [InlineData( "frozen", "Passthrough needs the live desktop · go live first" )]
    public void PassthroughIsRefusedWhereInputWouldNotReachWhatShows( string reason, string notice )
    {
        var s = reason == "unsupported" ? Scenario.Start( ) : Supported( );
        if ( reason == "board" )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }
        else if ( reason == "frozen" )
        {
            s.Command( CommandNames.ToggleFreeze );
            s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
                new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

            Assert.NotNull( s.App.State.Viewport.Frozen );
        }

        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Null( s.App.InputArea );
        Assert.Equal( notice, s.App.State.Notices.Text );
    }

    [Fact]
    public void PassthroughWaitsForAFreezeUnderWay( )
    {
        var s = Supported( )
            .Command( CommandNames.ToggleFreeze );

        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Equal( "Passthrough waits for what is under way to finish", s.App.State.Notices.Text );
    }

    [Fact]
    public void ABoardThatArrivesAnywayEndsPassthrough( )
    {
        var s = Supported( )
            .Command( CommandNames.TogglePassthrough );

        s.App.ApplyStart( "whiteboard" );

        Assert.False( s.App.Passthrough );
        Assert.Null( s.App.InputArea );
        Assert.Equal( "Passthrough off", s.App.State.Notices.Text );
    }

    [Fact]
    public void InputThatArrivesAnywayIsDroppedExceptOnTheChip( )
    {
        var s = Supported( )
            .Command( CommandNames.TogglePassthrough );

        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( )
            .Key( TestKeys.CtrlW )
            .Scroll( 2 )
            .Text( "typed" );

        Assert.True( s.App.Passthrough );
        Assert.Empty( s.Scene.Shapes );
        Assert.IsType<InheritBackground>( s.Scene.Background );

        // Holding the right button on the chip, then pressing left outside it, draws nothing either.
        var chip = s.App.InputArea!.Value;
        s
            .Press( chip.Center.X, chip.Center.Y, button: MouseButton.Right )
            .Move( 300, 300 )
            .Press( 300, 300 )
            .Release( )
            .Release( button: MouseButton.Right );

        Assert.Empty( s.Scene.Shapes );
        Assert.True( s.App.Passthrough );
    }

    [Fact]
    public void TheChipHasWholeEdgesSoItAnswersExactlyItsInputRegion( )
    {
        var s = Scenario.Start( size: new( 801, 601 ) );
        s.App.PassthroughSupported = true;

        s.Command( CommandNames.TogglePassthrough );

        var chip = s.App.InputArea!.Value;
        Assert.Equal( (MathF.Floor( chip.Left ), MathF.Floor( chip.Top ), MathF.Floor( chip.Right ), MathF.Floor( chip.Bottom )),
            (chip.Left, chip.Top, chip.Right, chip.Bottom) );

        s
            .Press( chip.Left - 0.25f, chip.Center.Y )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.True( s.App.Passthrough );
    }

    [Fact]
    public void AKeyHeldWhenPassthroughStartsIsForgottenAsItsReleaseNeverArrives( )
    {
        var s = Supported( )
            .Key( TestKeys.Tab )
            .Command( CommandNames.TogglePassthrough )
            .Key( TestKeys.Tab, pressed: false );

        var chip = s.App.InputArea!.Value;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( )
            .Press( 200, 300 )
            .Move( 300, 380 )
            .Release( );

        Assert.True( s.App.Passthrough );
        Assert.IsNotType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void ASmallOutputGetsAChipThatIsAllDrawOrNoPassthroughAtAll( )
    {
        var narrow = Scenario.Start( size: new( 200, 400 ) );
        narrow.App.PassthroughSupported = true;
        narrow.Command( CommandNames.TogglePassthrough );
        Assert.True( narrow.App.Passthrough );
        Assert.Contains( narrow.App.Build( ), node => node.Key.Owner == "passthrough-chip:draw" );
        Assert.DoesNotContain( narrow.App.Build( ), node => node.Key.Owner == "passthrough-chip:label" );

        narrow.App.ResizeViewport( new( 100, 400 ) );

        Assert.False( narrow.App.Passthrough );
        narrow.Command( CommandNames.TogglePassthrough );
        Assert.False( narrow.App.Passthrough );
        Assert.Equal( "Passthrough needs room for its Draw chip", narrow.App.State.Notices.Text );
    }

    [Fact]
    public void AModalOpenedAnyWayEndsPassthroughAndKeepsItsNotice( )
    {
        var s = Supported( )
            .Command( CommandNames.TogglePassthrough );

        s.App.OpenColorPicker( );

        Assert.False( s.App.Passthrough );

        var renamed = Supported( )
            .Command( CommandNames.TogglePassthrough );

        renamed.App.Execute( CommandNames.RenameScene );
        Assert.False( renamed.App.Passthrough );
        Assert.EndsWith( " · Passthrough off", renamed.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void TheChipTakesItsClicksAboveARecoveryNotice( )
    {
        var s = Scenario.Start( size: new( 600, 80 ) );
        s.App.PassthroughSupported = true;
        s.App.ShowRecoveryNotice( 2 );
        s.Command( CommandNames.TogglePassthrough );
        var chip = s.App.InputArea!.Value;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Release( );

        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
        Assert.Empty( s.Effects.OfType<DismissRecoveries>( ) );
    }

    [Fact]
    public void AnImageCropUnderWayEndsWhenPassthroughStarts( )
    {
        var s = Scenario
            .Start( session: ImageEditingTests.ImageSession( ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        s.App.PassthroughSupported = true;
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 30, grip.Y + 20 )
            .Release( );

        s.Command( CommandNames.TogglePassthrough );

        Assert.True( s.App.Passthrough );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "image-crop", StringComparison.Ordinal ) );
    }

    [Fact]
    public void PassthroughFromPresenterModeEndsItsClickHighlights( )
    {
        var s = Supported( )
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.TogglePassthrough );

        Assert.True( s.App.Passthrough );
        Click( s, "close" );
        s
            .Press( 300, 300 )
            .Release( );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PresentationVisual { Kind: PresentationKind.Click } );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ManualExitRespectsThePassthroughNoticeSetting( bool notice )
    {
        var s = Scenario.Start( new AppConfig { Passthrough = new( ) { Notice = notice } } );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );

        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Equal( notice ? "Passthrough off" : null, s.App.State.Notices.Text );
    }

    [Fact]
    public void RefusalWarningStillShowsWhenPassthroughNoticeIsOff( )
    {
        var s = Scenario.Start( new AppConfig { Passthrough = new( ) { Notice = false } } );

        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Equal( "Passthrough needs a layer-shell compositor", s.App.State.Notices.Text );
    }

    [Fact]
    public void AutomaticExitRespectsNoticeSettingAndPreservesOtherNotices( )
    {
        var quiet = Scenario.Start( new AppConfig { Passthrough = new( ) { Notice = false } } );
        quiet.App.PassthroughSupported = true;
        quiet.Command( CommandNames.TogglePassthrough );

        quiet.App.ApplyStart( "whiteboard" );

        Assert.False( quiet.App.Passthrough );
        Assert.Null( quiet.App.State.Notices.Text );

        var withStale = Supported( )
            .Command( CommandNames.TogglePassthrough );

        withStale.App.ApplyConfiguration( withStale.App.State.Config with { Passthrough = new( ) { Notice = false } } );

        withStale.App.ApplyStart( "whiteboard" );

        Assert.False( withStale.App.Passthrough );
        Assert.Null( withStale.App.State.Notices.Text );

        var renamed = Scenario.Start( new AppConfig { Passthrough = new( ) { Notice = false } } );
        renamed.App.PassthroughSupported = true;
        renamed.Command( CommandNames.TogglePassthrough );

        renamed.App.Execute( CommandNames.RenameScene );

        Assert.False( renamed.App.Passthrough );
        Assert.EndsWith( " · Passthrough off", renamed.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void HidingTheOverlayEndsPassthrough( )
    {
        var s = Supported( )
            .Command( CommandNames.TogglePassthrough );

        s.App.Suspend( );

        Assert.False( s.App.Passthrough );
        Assert.Null( s.App.InputArea );
    }

    /// <summary>Clicks a part of the chip: <c>draw</c> or <c>close</c>.</summary>
    internal static Scenario Click( Scenario s, string part )
    {
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "passthrough-chip:" + part ).Bounds;

        return s
            .Press( bounds.Center.X, bounds.Center.Y )
            .Release( );
    }

    private static Scenario Supported( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;

        return s;
    }
}
