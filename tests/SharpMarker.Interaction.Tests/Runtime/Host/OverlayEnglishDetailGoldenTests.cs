using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Additional English coverage generated on the archived, unmodified pre-extraction application.</summary>
public sealed class OverlayEnglishDetailGoldenTests
{
    [Fact]
    public void NestedMenusFrozenStatusAndTransientBadgesStayUnchanged( )
    {
        var text = new StringBuilder( );
        Menus( text );
        Frozen( text );
        Badges( text );
        Sessions( text );

        GoldenFile.AssertMatches( text.ToString( ), nameof( OverlayEnglishDetailGoldenTests ) );
    }

    private static void Menus( StringBuilder text )
    {
        string[][] paths = [["Board", "New board"], ["Pages", "Move to board"], ["Pages", "Copy to board"]];
        foreach ( var path in paths )
        {
            var s = Scenario.Start( size: new( 1280, 814 ) ).Press( 600, 500, button: MouseButton.Right ).Release( button: MouseButton.Right );
            foreach ( var label in path )
            {
                Click( s, label );
            }

            Capture( text, string.Join( " / ", path ), s );
        }

        var boards = Scenario.Start( size: new( 1280, 814 ) ).Command( CommandNames.ToggleSceneList );
        boards.App.SettleVisualTransitions( );
        var board = boards.App.Build( ).First( node => node.Key.Owner == TestNodeNames.BoardsBoard && node.Payload is WidgetVisual { Label: "Blackboard" } );
        boards.Press( board.Bounds.Center.X, board.Bounds.Center.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Capture( text, "Board actions", boards );
        Click( boards, "Delete…" );
        Capture( text, "Delete board", boards );

        var pages = Scenario.Start( size: new( 1280, 814 ) ).Command( CommandNames.ToggleSceneList );
        pages.App.SettleVisualTransitions( );
        var card = pages.App.Build( ).First( node => node.Payload is WidgetVisual { Kind: WidgetKind.PageCard } );
        pages.Press( card.Bounds.Center.X, card.Bounds.Center.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Capture( text, "Page actions", pages );
    }

    private static void Click( Scenario s, string label )
    {
        var node = s.App.Build( ).First( node => node.Payload is WidgetVisual widget && widget.Label == label );
        s.Press( node.Bounds.Center.X, node.Bounds.Center.Y ).Release( );
    }

    private static void Frozen( StringBuilder text )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) ).Command( CommandNames.ToggleFreeze );
        var request = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( request, new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );
        Capture( text, "Frozen", s );
        s.Command( CommandNames.ZoomIn ).Command( CommandNames.ToggleZoomLock );
        Capture( text, "Frozen and zoom locked", s );
    }

    private static void Badges( StringBuilder text )
    {
        foreach ( var tool in new[] { CommandNames.EnterRectangleMode, CommandNames.EnterEllipseMode, CommandNames.EnterLineMode,
                     CommandNames.EnterArrowMode, CommandNames.EnterTriangleMode, CommandNames.EnterParallelogramMode,
                     CommandNames.EnterRhombusMode, CommandNames.EnterPolygonMode, CommandNames.EnterRedactionMode } )
        {
            var s = Scenario.Start( size: new( 858, 600 ) ).Command( tool ).Press( 100, 100 ).Move( 220, 180 );
            Capture( text, tool, s );
        }

        var circle = Scenario.Start( size: new( 858, 600 ) ).Key( TestKeys.S ).Press( 460, 300 );
        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            circle.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        circle.Release( );
        Assert.Contains( circle.App.Build( ), node => node.Key.Owner == "recognition-chip" );
        Capture( text, "Recognized circle", circle );
    }

    private static void Sessions( StringBuilder text )
    {
        var saved = new DateTimeOffset( new DateTime( 2026, 10, 8, 13, 33, 0, DateTimeKind.Local ) );
        foreach ( var bytes in new long?[] { null, 0, 1536, 1_500_000 } )
        {
            var s = Scenario.Start( size: new( 1280, 800 ) ).Command( CommandNames.NewScene );
            s.App.ConfigureSessions( new( "My session", saved, bytes, [new( "Earlier session", "token" )], true ) );
            s.Command( CommandNames.OpenSessionPanel );
            Capture( text, "Sessions " + bytes, s );
        }
    }

    private static void Capture( StringBuilder text, string name, Scenario s )
    {
        text.AppendLine( "--- " + name );
        foreach ( var node in s.App.Build( ) )
        {
            switch ( node.Payload )
            {
                case WidgetVisual widget:
                    text.AppendLine( widget.Label + " | " + widget.Detail );

                    break;
                case StatusVisual status:
                    text.AppendLine( status.Text + " | " + status.Notice );

                    break;
                case SizeBadgeVisual badge:
                    text.AppendLine( badge.Text );

                    break;
                case ChipVisual chip:
                    text.AppendLine( chip.Label );

                    break;
            }
        }
    }
}
