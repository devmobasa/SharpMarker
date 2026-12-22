using System.Collections.Immutable;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Captured before extraction, through the existing runtime and visual contracts. This test also runs on the pre-extraction main.</summary>
public sealed partial class OverlayEnglishGoldenTests
{
    private static readonly Size2 Screen = new( 1920, 4000 );

    /// <summary>The notices that offer buttons, each shown as a toast under its name.</summary>
    private static readonly string[] Toasts = ["board-deleted", "chrome-mode", "live-desktop", "page-deleted", "restored", "saved"];

    [Fact]
    public void OverlayEnglishRemainsUnchanged( )
    {
        var text = new StringBuilder( );
        Catalogues( text );
        Menus( text );
        Status( text );
        Properties( text );
        Tour( text );
        Panels( text );
        Feedback( text );
        Notices( text );

        GoldenFile.AssertMatches( text.ToString( ), nameof( OverlayEnglishGoldenTests ) );
    }

    private static void Catalogues( StringBuilder text )
    {
        var s = Scenario.Start( size: Screen );
        foreach ( var command in s.App.Commands.Help( ) )
        {
            text.AppendLine( $"Help | {command.Id.Value} | {command.Category} | {command.Label}" );
        }

        foreach ( var query in new[] { "", "line", "save" } )
        {
            foreach ( var command in s.App.Commands.Search( query ) )
            {
                text.AppendLine( $"Palette {query} | {command.Id.Value} | {command.Category} | {command.Label}" );
            }

            var panel = Scenario.Start( size: Screen ).Command( CommandNames.OpenCommandPalette ).Text( query );
            Capture( text, "Palette " + query, panel );
        }

        Capture( text, "Help", s.Command( CommandNames.ToggleHelp ) );
        Capture( text, "Help empty", s.Text( "no-command-matches-this" ) );
    }

    private static void Menus( StringBuilder text )
    {
        var s = Scenario.Start( size: Screen );
        s.Press( 600, 500, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Capture( text, "Menu root", s );
        var panes = s.App.Build( ).Where( node => node.Payload is WidgetVisual { Opens: true } )
            .Select( node => (( WidgetVisual ) node.Payload).Label ).ToArray( );
        foreach ( var pane in panes )
        {
            var menu = Scenario.Start( size: Screen ).Press( 600, 500, button: MouseButton.Right ).Release( button: MouseButton.Right );
            var row = menu.App.Build( ).Single( node => node.Payload is WidgetVisual widget && widget.Opens && widget.Label == pane );
            menu.Press( row.Bounds.Center.X, row.Bounds.Center.Y ).Release( );
            Capture( text, "Menu " + pane, menu );
        }

        Capture( text, "Radial", Scenario.Start( size: Screen ).Move( 600, 500 ).Command( CommandNames.ToggleRadialMenu ) );
    }

    private static void Status( StringBuilder text )
    {
        foreach ( var tool in Enum.GetValues<Tool>( ) )
        {
            var session = Session.Create( );
            session = session with { Tools = session.Tools with { CurrentTool = tool } };
            var s = Scenario.Start( session: session, size: Screen );
            Capture( text, "Tool " + tool, s );
            Capture( text, "Tool Properties " + tool, s.Command( CommandNames.OpenSelectionProperties ) );
        }

        foreach ( var command in new[] { CommandNames.ToggleLaserPointer, CommandNames.ToggleSpotlight, CommandNames.TogglePassthrough,
                     CommandNames.ToggleHighlightPointer, CommandNames.ToggleToolbar, CommandNames.TogglePresenterMode, CommandNames.ToggleInputHud } )
        {
            Capture( text, command, Scenario.Start( size: Screen ).Command( command ) );
        }

        Capture( text, "Selection", Scenario.Start( size: Screen ).Press( 600, 500 ).Move( 700, 600 ).Release( )
            .Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ) );
        var passing = Scenario.Start( size: Screen );
        passing.App.PassthroughSupported = true;
        Capture( text, "Passthrough", passing.Command( CommandNames.TogglePassthrough ) );
    }

    private static void Tour( StringBuilder text )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) );
        for ( var step = 0; step < 6; step++ )
        {
            Capture( text, "Tour " + step, s );
            var card = s.App.Build( ).Select( node => node.Payload ).OfType<TourCardVisual>( ).Single( );
            var next = TourCardLayout.NextBox( card.Panel ).Center;
            s.Press( next.X, next.Y ).Release( );
        }

        text.AppendLine( "Tour complete | " + s.App.State.Notices.Text );
    }

    private static void Panels( StringBuilder text )
    {
        var color = Scenario.Start( size: Screen );
        color.App.OpenColorPicker( );
        Capture( text, "Color picker", color );
        foreach ( var command in new[] { CommandNames.EditBoard, CommandNames.OpenSelectionProperties, CommandNames.OpenSessionPanel,
                     CommandNames.PeekBoards, CommandNames.ReplayTour } )
        {
            Capture( text, command, Scenario.Start( size: Screen ).Command( command ) );
        }
    }

    private static void Notices( StringBuilder text )
    {
        foreach ( var command in new[] { CommandNames.Undo, CommandNames.Redo, CommandNames.CopyShapes, CommandNames.DeleteSelected,
                     CommandNames.NewScene, CommandNames.DeleteScene, CommandNames.IncreaseThickness, CommandNames.ToggleWhiteboard,
                     CommandNames.ToggleBlackboard, CommandNames.TogglePassthrough, CommandNames.RedactionBlur, CommandNames.SaveCanvasPng } )
        {
            var s = Scenario.Start( size: Screen ).Command( command );
            text.AppendLine( command + " | " + s.App.State.Notices.Text + Toast( s ) );
        }
    }

    /// <summary>A notice that offers buttons shows as a toast instead of in the status line: its message, then its buttons' labels.</summary>
    private static string Toast( Scenario s ) => string.Concat( s.App.Build( )
        .Where( node => Toasts.Any( toast => node.Key.Owner.StartsWith( toast + ":", StringComparison.Ordinal ) ) )
        .Select( node => node.Payload ).OfType<WidgetVisual>( ).Select( widget => " | " + widget.Label ) );

    private static void Feedback( StringBuilder text )
    {
        var saved = Scenario.Start( size: Screen ).Command( CommandNames.SaveCanvasPng );
        saved.Complete( Assert.Single( saved.Effects.OfType<ExportCanvas>( ) ), new OperationMessage( "Saved sample.png", SavedPath: "/sample.png" ) );
        Capture( text, "Saved toast", saved );
        var tip = Scenario.Start( size: Screen );
        tip.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );
        for ( var index = 0; index < 3; index++ )
        {
            tip.Press( 600, 500 ).Move( 700, 600 ).Release( );
        }

        for ( var index = 0; index < 3; index++ )
        {
            var undo = tip.App.Build( ).Single( node => node.Key.Owner == "toolbar:edit.undo" ).Bounds.Center;
            tip.Press( undo.X, undo.Y ).Release( );
        }

        Capture( text, "Shortcut tip", tip );
        var hud = Scenario.Start( new AppConfig { InputHud = new( ) { Enabled = true, ShowMouse = true } }, size: Screen );
        foreach ( var button in Enum.GetValues<MouseButton>( ) )
        {
            hud.Press( 600, 500, button: button ).Release( button: button );
            Capture( text, "HUD " + button, hud );
            hud.Key( TestKeys.Escape );
        }

        Capture( text, "HUD wheel", hud.Scroll( 1 ).Scroll( -1 ) );
        var pen = Scenario.Start( size: Screen );
        var chip = pen.App.Build( ).Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;
        Capture( text, "Pen feel", pen.Press( chip.X, chip.Y ).Release( ) );
        var review = Scenario.Start( size: Screen ).Command( CommandNames.ReviewCanvasPng );
        review.Complete( Assert.Single( review.Effects.OfType<StartReviewPreparation>( ) ), new ReviewImage( new byte[] { 1 }, new byte[] { 2 },
            400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        Capture( text, "Capture review", review );
    }

    private static void Capture( StringBuilder text, string surface, Scenario s )
    {
        text.AppendLine( "--- " + surface );
        foreach ( var node in s.App.Build( ) )
        {
            Payload( text, node.Payload );
        }
    }

    private static void Payload( StringBuilder text, object payload )
    {
        switch ( payload )
        {
            case ChipVisual chip:
                text.AppendLine( chip.Label );

                break;
            case WidgetVisual widget:
                text.AppendLine( $"{widget.Label} | {widget.Detail} | {widget.Shortcut}" );

                break;
            case InlineTextFieldVisual field:
                text.AppendLine( $"{(field.Composed.Length == 0 ? field.Placeholder : field.Composed)} |  | " );

                break;
            case StatusVisual status:
                text.AppendLine( status.Text + " | " + status.Notice );
                foreach ( var segment in status.Segments )
                {
                    text.AppendLine( segment.Label + " | " + segment.Tooltip );
                }

                break;
            case RadialMenuVisual radial:
                foreach ( var choice in radial.Tools.Concat( radial.Children ) )
                {
                    text.AppendLine( choice.Label + " | " + choice.Key );
                }

                break;
            case TourCardVisual card:
                text.AppendLine( card.Eyebrow + " | " + card.Title + " | " + card.NextLabel );
                text.AppendLine( string.Join( " ", card.Body ) );
                foreach ( var task in card.Tasks )
                {
                    text.AppendLine( task.Label + " | " + task.Key );
                }

                break;
            case PenFeelVisual pen:
                foreach ( var meter in pen.Meters )
                {
                    text.AppendLine( meter.Title + " | " + meter.Level + " | " + meter.Hint );
                }

                break;
        }
    }
}
