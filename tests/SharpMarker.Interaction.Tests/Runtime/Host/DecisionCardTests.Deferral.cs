using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The card is deferred by its Later button, or by Escape once it has keyboard focus. It has no close button: the × that sat in its
/// top-right corner did what Later does, and the message uses that room now.
/// </summary>
public sealed partial class DecisionCardTests
{
    /// <summary>The centre of the 30-pixel × that sat flush in the card's top-right corner, measured from that corner.</summary>
    private const float FormerCloseCentre = 15;

    /// <summary>Button widths are a share of the row, so their edges may differ from the card's in the last bits of a float.</summary>
    private const float Tolerance = 0.001f;

    [Fact]
    public void TheCardHasNoCloseButtonAndAPressInItsTopRightCornerDefersNothing( )
    {
        var s = Scenario.StartCanvas( );
        s.App.ShowRecoveryNotice( 2 );
        var card = Card( s );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recoveries:close" );
        Assert.Equal( ["Open sessions", "Dismiss all", "Later"], CardButtons( s ) );

        s
            .Press( card.Right - FormerCloseCentre, card.Top + FormerCloseCentre )
            .Release( );

        Assert.Contains( "recoveries", s.Surfaces );
        Assert.DoesNotContain( "waiting", s.DisplayText( ), StringComparison.Ordinal );
        Assert.DoesNotContain( s.Effects, effect => effect is DismissRecoveries );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void LaterWhileConfirmingDefersTheCardWithoutDeleting( )
    {
        var s = Scenario.Start( );
        s.App.RecordingFound( );
        s.Command( CommandNames.DiscardRecording );

        Assert.Equal( ["Delete", "Keep", "Later"], CardButtons( s ) );

        Click( s, "Later" );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        Assert.Contains( "1 waiting", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Empty( s.Effects.OfType<DiscardScreenRecording>( ) );
        Assert.True( s.App.State.UnfinishedRecording );
    }

    /// <summary>The heading and its details span the card between equal insets, on a wide output and on a narrow one.</summary>
    [Theory]
    [InlineData( 800, 2 )]
    [InlineData( 400, 2 )]
    public void TheMessageSpansTheCardBetweenEqualInsets( float width, int lines )
    {
        var s = Scenario.Start( size: new( width, 600 ) );
        ShowConfigurationProblem( s );
        var card = Card( s );
        var labels = MessageLines( s );

        Assert.Equal( lines, labels.Length );
        Assert.All( labels, label => Assert.Equal( label.Left - card.Left, card.Right - label.Right ) );
    }

    /// <summary>The buttons share the row equally between the card's insets, the same edges the message has.</summary>
    [Theory]
    [InlineData( 800, 2 )]
    [InlineData( 400, 2 )]
    [InlineData( 800, 3 )]
    [InlineData( 400, 3 )]
    public void TheButtonRowSpansTheCardBetweenEqualInsets( float width, int buttons )
    {
        var s = Scenario.Start( size: new( width, 600 ) );
        ShowDecisionWithButtons( s, buttons );
        var card = Card( s );
        var row = ButtonRow( s );
        var message = MessageLines( s )[0];

        Assert.Equal( buttons, row.Length );
        Assert.Equal( row[0].Left - card.Left, card.Right - row[^1].Right, Tolerance );
        Assert.All( row, button => Assert.Equal( row[0].Width, button.Width, Tolerance ) );
        Assert.Equal( message.Left, row[0].Left, Tolerance );
        Assert.Equal( message.Right, row[^1].Right, Tolerance );
    }

    /// <summary>The configuration problem offers Settings and Later; recovery copies offer Open sessions, Dismiss all and Later.</summary>
    private static void ShowDecisionWithButtons( Scenario s, int buttons )
    {
        if ( buttons == 2 )
        {
            ShowConfigurationProblem( s );

            return;
        }

        s.App.ShowRecoveryNotice( 2 );
    }

    /// <summary>A configuration file that could not be read: a heading over its details.</summary>
    private static void ShowConfigurationProblem( Scenario s )
    {
        var notice = new ConfigurationFileNotice( "config.json", SettingsError.Io, true );
        s.App.ShowDecision( new( DecisionKind.Configuration, "config", notice, DecisionResolution.Settings ) );
    }

    private static Rect2 Card( Scenario s ) => s.App.Build( )
        .Single( node => node.Key.Owner == "recoveries" ).Bounds;

    private static Rect2[] MessageLines( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == "recoveries:label" )
        .Select( node => node.Bounds )
        .ToArray( );

    private static Rect2[] ButtonRow( Scenario s ) => s.App.Build( )
        .Where( IsCardButton )
        .Select( node => node.Bounds )
        .ToArray( );

    private static string[] CardButtons( Scenario s ) => s.App.Build( )
        .Where( IsCardButton )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Select( visual => visual.Label )
        .ToArray( );

    private static bool IsCardButton( DisplayNode node ) => node.Key.Owner.StartsWith( "recoveries:", StringComparison.Ordinal ) &&
        node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton };
}
