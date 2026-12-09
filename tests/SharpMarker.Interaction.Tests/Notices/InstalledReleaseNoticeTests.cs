using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InstalledReleaseNoticeTests
{
    private const string Release = "1.0.1";

    [Theory]
    [InlineData( false, "What's new… · Updated to 1.0.1" )]
    [InlineData( true, "更新内容… · 已更新到 1.0.1" )]
    public void AQuestionDefersTheReleaseCueUntilTheDrawingReturns( bool chinese, string label )
    {
        var config = new AppConfig { Overlay = new( ) { ZoomPillOnlyWhenZoomed = true } };
        var s = Scenario.Start( config, size: new( 1280, 800 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );
        s.App.DirectCapture = true;
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );
        var capture = Assert.Single( question.Opening.Effects.OfType<CaptureBackground>( ) );
        var desktop = new AssetId( new string( 'e', 64 ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( desktop, true ), new byte[] { 1 } ) );

        s.Effects.AddRange( s.App.OfferInstalledRelease( Release ).Effects );
        s.Advance( config.Overlay.NoticeMs + 1 );

        Assert.Null( question.Result );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), effect => effect.Document.LastNotifiedRelease == Release );
        Assert.DoesNotContain( Assert.IsType<StatusVisual>( Status( s ).Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );

        s.Effects.AddRange( s.App.EndScreenQuestion( question ).Effects );

        Assert.Single( s.Effects.OfType<SaveOnboarding>( ), effect => effect.Document.LastNotifiedRelease == Release );
        var cue = Assert.Single( Assert.IsType<StatusVisual>( Status( s ).Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );
        Assert.Equal( label, cue.Segment.Label );
    }

    [Theory]
    [InlineData( false, "Updated to 1.0.1", "What's new…" )]
    [InlineData( true, "已更新到 1.0.1", "更新内容…" )]
    public void TheNoticeWaitsForDrawingToEndAndItsButtonOpensTheReleaseCard( bool chinese, string message, string label )
    {
        var config = new AppConfig { Overlay = new( ) { ZoomPillOnlyWhenZoomed = true } };
        var s = Scenario.Start( config, size: new( 1280, 800 ), uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        s.Press( 1190, 725 );
        s.Move( 1230, 775 );
        var arrived = s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed }, releaseNotice: Release );

        var quietStatus = Status( s );
        Assert.DoesNotContain( Assert.IsType<StatusVisual>( quietStatus.Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );
        Assert.DoesNotContain( arrived.Effects, effect => effect is SaveOnboarding { Document.LastNotifiedRelease: Release } );

        s.Release( );
        s.Press( 1230, 775 );
        s.Move( 1170, 700 );
        s.Release( );

        Assert.Equal( 2, s.App.State.Scene.Shapes.Length );
        Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
        var saved = Assert.Single( s.Effects.OfType<SaveOnboarding>( ), effect => effect.Document.LastNotifiedRelease == Release );
        var status = Status( s );
        Assert.Equal( quietStatus.Bounds.Height, status.Bounds.Height );
        var cue = Assert.Single( Assert.IsType<StatusVisual>( status.Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );
        Assert.Equal( $"{label} · {message}", cue.Segment.Label );

        s.Move( cue.Hit.Center.X, cue.Hit.Center.Y );
        s.Advance( 400 );

        Assert.NotNull( Assert.IsType<StatusVisual>( Status( s ).Payload ).Hovered );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "status:tooltip" );

        s.Press( cue.Hit.Center.X, cue.Hit.Center.Y );
        s.Release( );

        Assert.Equal( "whats-new", Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Section );
        Assert.DoesNotContain( Assert.IsType<StatusVisual>( Status( s ).Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );

        var restarted = Scenario.Start( size: new( 1280, 800 ) );
        restarted.App.ConfigureOnboarding( saved.Document, releaseNotice: Release );

        Assert.DoesNotContain( Assert.IsType<StatusVisual>( Status( restarted ).Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );
    }

    [Theory]
    [InlineData( BadgePosition.BottomLeft )]
    [InlineData( BadgePosition.BottomRight )]
    public void TheCueKeepsExistingControlsAtTheirOriginalHitRectangles( BadgePosition position )
    {
        var config = new AppConfig { Overlay = new( ) { StatusBarPosition = position, ZoomPillOnlyWhenZoomed = true } };
        var s = Scenario
            .Start( config, size: new( 1280, 800 ) )
            .Command( CommandNames.EnterPenMode );

        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );
        var before = Assert.IsType<StatusVisual>( Status( s ).Payload );
        var color = Assert.Single( before.Parts, part => part.Segment.Action == StatusAction.Color );

        s.App.OfferInstalledRelease( Release );
        var status = Status( s );
        var after = Assert.IsType<StatusVisual>( status.Payload );
        var cue = Assert.Single( after.Parts, part => part.Segment.Action == StatusAction.WhatsNew );
        var outerPadding = position == BadgePosition.BottomRight ? status.Bounds.Left + 1 : status.Bounds.Right - 1;

        s.Press( outerPadding, cue.Hit.Center.Y );
        s.Release( );

        Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( before.Parts, after.Parts.Where( part => part.Segment.Action != StatusAction.WhatsNew ) );
        Assert.True( status.Bounds.Encloses( cue.Hit ) );

        s.Press( color.Hit.Center.X, color.Hit.Center.Y );
        s.Release( );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
    }

    [Fact]
    public void SwitchingLanguagesInThePaletteTranslatesTheWholeVisibleCue( )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Ui = new( ) { Language = UiLanguageNames.English } };
        var s = Scenario.Start( config, size: new( 1280, 800 ), uiText: UiText.English );
        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed }, releaseNotice: Release );
        var expiry = s.App.State.Notices.Deadline;

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Interface language" )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Down )
            .Key( TestKeys.Down )
            .Key( TestKeys.Enter );

        Assert.Equal( UiLanguageNames.SimplifiedChinese, Assert.Single( s.Effects.OfType<ChangeInterfaceLanguage>( ) ).Config.Ui.Language );

        s.App.ApplyInterfaceLanguage( UiText.SimplifiedChinese );

        var cue = Assert.Single( Assert.IsType<StatusVisual>( Status( s ).Payload ).Parts, part => part.Segment.Action == StatusAction.WhatsNew );
        Assert.Equal( "更新内容… · 已更新到 1.0.1", cue.Segment.Label );
        Assert.Equal( expiry, s.App.State.Notices.Deadline );
    }

    private static DisplayNode Status( Scenario scenario ) => Assert.Single( scenario.App.Build( ), node => node.Payload is StatusVisual );
}
