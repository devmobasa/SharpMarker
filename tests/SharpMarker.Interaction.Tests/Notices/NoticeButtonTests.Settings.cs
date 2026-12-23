using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class NoticeButtonTests
{
    [Fact]
    public void AChineseConfigurationConditionOffersTheLocalizedShortcutsAction( )
    {
        var s = Scenario.Start( uiText: UiText.SimplifiedChinese );
        s.App.ShowDecision( new( DecisionKind.Configuration, "config", new ConfigurationIssuesNotice( "config.json", 1,
            "keybindings.tool.pen", SettingsError.InvalidValue ), DecisionResolution.Shortcuts ) );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual visual && visual.Label == UiText.SimplifiedChinese.Feedback.Shortcuts );
        Assert.False( s.App.NoticeToastShown );
    }

    /// <summary>
    /// The offer comes from outside an input. The open Properties panel has already made room for the toast in the first frame that shows it,
    /// so a later input finds nothing left to settle and the next frame is the same.
    /// </summary>
    [Fact]
    public void AnOfferOfTheSettingsIsSettledBeforeTheNextFrame( )
    {
        var s = WithOpenProperties( );

        s.App.OfferSettings( "The update settings are not valid.", new( "daemon", "updateCheckHours" ) );

        AssertSettled( s );
    }

    /// <summary>
    /// A save that gives the drawing a new identity ends the Undo offered for the old one: its toast goes with the change, not at the next
    /// input.
    /// </summary>
    [Fact]
    public void ANewIdentityOfTheDrawingIsSettledBeforeTheNextFrame( )
    {
        var s = Scenario
            .Start( )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( )
            .Command( CommandNames.ClearCanvas );

        Assert.True( s.App.NoticeToastShown );

        var info = s.Session.Info;

        s.App.AdoptSavedIdentity( info.Id, info with { Id = Guid.NewGuid( ) } );

        Assert.False( s.App.NoticeToastShown );
        AssertSettled( s );
    }

    private static Scenario WithOpenProperties( ) => Scenario
        .Start( )
        .Press( 300, 300 )
        .Move( 360, 340 )
        .Release( )
        .Command( CommandNames.SelectAllObjects )
        .Command( CommandNames.OpenSelectionProperties );

    /// <summary>A tick at the same time settles again and changes nothing that a frame shows.</summary>
    private static void AssertSettled( Scenario s )
    {
        var shown = s.App.Build( );
        s.Send( s.TickAfter( 0 ) );

        Assert.Equal( shown, s.App.Build( ) );
    }
}
