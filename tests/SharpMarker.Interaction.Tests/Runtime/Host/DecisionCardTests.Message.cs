using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The message reads as a heading over quieter details: the text before its first separator is what happened, the rest the facts. The
/// card is as wide as the longer of the two lines, never narrower than its usual width. A problem has a warning bar beside its message.
/// </summary>
public sealed partial class DecisionCardTests
{
    /// <summary>The card's usual width, which a message that fits leaves as it is.</summary>
    private const float UsualWidth = 452;

    /// <summary>The padding a left-aligned label keeps clear before its text.</summary>
    private const float MarkRoom = 8;

    [Fact]
    public void TheMessageReadsAsAHeadingOverItsDetails( )
    {
        var s = Scenario.Start( );
        ShowConfigurationProblem( s );

        var lines = MessageVisuals( s );

        Assert.Equal( [WidgetKinds.NoticeHeading, WidgetKinds.NoticeDetail], lines.Select( line => line.Kind ) );
        Assert.Equal( "Configuration not applied: config.json", lines[0].Label );
        Assert.Equal( "could not read or write the file · keeping previous settings", lines[1].Label );
    }

    [Fact]
    public void AMessageWithoutASeparatorIsAHeadingAlone( )
    {
        var s = Scenario.Start( );
        s.App.ShowRecoveryNotice( 2 );

        var line = Assert.Single( MessageVisuals( s ) );

        Assert.Equal( WidgetKinds.NoticeHeading, line.Kind );
        Assert.Equal( "2 recovery copies found", line.Label );
    }

    /// <summary>The place in the queue closes the details, after the facts it follows.</summary>
    [Fact]
    public void ThePlaceInTheQueueEndsTheDetails( )
    {
        var s = Scenario.Start( );
        s.App.ShowRecoveryNotice( 2 );
        ShowConfigurationProblem( s );

        var lines = MessageVisuals( s );

        Assert.Equal( ["2 recovery copies found", "1 of 2"], lines.Select( line => line.Label ) );
    }

    /// <summary>Both lines fit in the usual width, so the card keeps it, where the whole message on one line widened it.</summary>
    [Fact]
    public void TheCardIsAsWideAsItsLongerLine( )
    {
        var s = Scenario.Start( size: new( 1600, 600 ) );
        ShowConfigurationProblem( s );

        Assert.Equal( UsualWidth, Card( s ).Width );
    }

    /// <summary>A problem's card has a bar beside its message, inside the label's padding, so the text keeps its place; a finding has none.</summary>
    [Fact]
    public void AProblemIsMarkedBesideItsMessageAndAFindingIsNot( )
    {
        var s = Scenario.Start( );
        ShowConfigurationProblem( s );

        var mark = Assert.Single( s.App.Build( ), node => node.Key.Owner == "recoveries:mark" );
        var lines = MessageLines( s );

        Assert.Equal( WidgetKinds.NoticeMark, Assert.IsType<WidgetVisual>( mark.Payload ).Kind );
        Assert.Equal( lines[0].Left, mark.Bounds.Left );
        Assert.True( mark.Bounds.Width < MarkRoom, "The bar stays inside the label's padding: " + mark.Bounds.Width );
        Assert.Equal( (lines[0].Top, lines[^1].Bottom), (mark.Bounds.Top, mark.Bounds.Bottom) );

        Click( s, "Later" );
        s.App.ShowRecoveryNotice( 2 );

        Assert.Contains( "recoveries", s.Surfaces );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recoveries:mark" );
    }

    private static WidgetVisual[] MessageVisuals( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == "recoveries:label" )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .ToArray( );
}
