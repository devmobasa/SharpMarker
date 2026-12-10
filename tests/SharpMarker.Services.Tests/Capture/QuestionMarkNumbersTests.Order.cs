using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed partial class QuestionMarkNumbersTests
{
    [Theory]
    [InlineData( false, "Add note…", "Make this 1", "Number", "en" )]
    [InlineData( true, "添加备注…", "设为 1 号", "编号", "zh-CN" )]
    public void BadgeMenuMovesAMarkAndKeepsTheChosenOrderInTheBundle( bool chinese, string note, string first, string number, string language )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        using var layout = new SkiaTextLayoutEngine( );
        var (s, question, desktop, png) = Open( 1, text: text, textLayout: layout );
        DrawThreeMarks( s );
        var annotation = chinese ? "向左移动" : "move this left";
        s.Key( "N" ).Text( annotation ).Key( TestKeys.Enter );
        var earlier = MarkIds( s );
        var depth = s.UndoCount;

        var badge = BadgeBounds( s, 3 ).Center;
        s.Move( badge.X, badge.Y );
        SaveControlShot( s, png, $"badge-hover-{language}.png" );

        s.Press( badge.X, badge.Y ).Release( );
        SaveControlShot( s, png, $"badge-left-menu-{language}.png" );

        Assert.Contains( MenuLabels( s ), label => label == note );
        Assert.Contains( MenuLabels( s ), label => label == first );
        Assert.Contains( MenuLabels( s ), label => label == number );
        Assert.Equal( 3, s.Scene.Shapes.Length );

        ClickMenuLabel( s, number );
        ClickMenuLabel( s, "2" );
        Assert.Equal( [earlier[0], earlier[2], earlier[1]], MarkIds( s ) );
        Assert.Equal( depth + 1, s.UndoCount );

        s.Command( CommandNames.Undo );
        Assert.Equal( earlier, MarkIds( s ) );
        s.Command( CommandNames.Redo );

        s.Command( CommandNames.EnterRectangleMode ).Press( 710, 380 ).Move( 760, 445 ).Release( );
        var added = s.Scene.Shapes[^1].Id;
        Assert.Equal( [earlier[0], earlier[2], earlier[1], added], MarkIds( s ) );

        var bundle = Submit( s, question, desktop );
        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var marks = manifest.RootElement.GetProperty( "marks" );
        var summary = File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) );

        Assert.Equal( [1, 2, 3, 4], marks.EnumerateArray( ).Select( item => item.GetProperty( "number" ).GetInt32( ) ) );
        Assert.Equal( 580, marks[1].GetProperty( "pixels" ).GetProperty( "left" ).GetInt32( ) );
        Assert.Equal( annotation, marks[1].GetProperty( "note" ).GetString( ) );
        Assert.Contains( $"- #2 rectangle (0.58, 0.55): {annotation}", summary );
    }

    [Fact]
    public void PaletteCanNumberTheSelectedMarkWhenBadgesAreHidden( )
    {
        var (s, question, desktop, _) = Open( 1 );
        DrawThreeMarks( s );
        s.App.ApplyConfiguration( new AppConfig { Daemon = new( ) { ShowQuestionMarkNumbers = false } } );
        s.Command( CommandNames.EnterSelectMode ).Press( 580, 431 ).Release( );

        s.Key( "Ctrl+K" ).Text( "Set mark number" ).Key( TestKeys.Enter );
        s.Key( "Home" ).Key( TestKeys.Enter );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is QuestionMarksVisual );

        var bundle = Submit( s, question, desktop );
        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );

        Assert.Equal( 580, manifest.RootElement.GetProperty( "marks" )[0].GetProperty( "pixels" ).GetProperty( "left" ).GetInt32( ) );
    }

    [Fact]
    public void BadgePressKeepsTheCanvasFromDrawingAndTheNextPressBesideItDraws( )
    {
        var (s, _, _, _) = Open( 1 );
        DrawThreeMarks( s );
        var plate = BadgeBounds( s, 3 );
        var center = plate.Center;

        s.Press( center.X, center.Y ).Move( center.X + 30, center.Y ).Release( );

        Assert.Equal( 3, s.Scene.Shapes.Length );

        s.Press( plate.Right + 2, center.Y ).Move( plate.Right + 34, center.Y + 16 ).Release( );

        Assert.Equal( 4, s.Scene.Shapes.Length );
    }

    private static ShapeId[] MarkIds( Scenario s ) => [.. CurrentBadges( s ).Marks.Select( mark => mark.Shape.Id )];

    private static QuestionMarksVisual CurrentBadges( Scenario s ) =>
        Assert.IsType<QuestionMarksVisual>( Assert.Single( s.App.Build( ), node => node.Payload is QuestionMarksVisual ).Payload );

    private static Rect2 BadgeBounds( Scenario s, int number )
    {
        var visual = CurrentBadges( s );
        var badge = Assert.Single( visual.Badges, badge => badge.Number == number );

        return visual.ToScreen.Transform( badge.Bounds );
    }

    private static void OpenBadgeMenu( Scenario s, int number )
    {
        var center = BadgeBounds( s, number ).Center;
        s.Press( center.X, center.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
    }

    private static IEnumerable<string> MenuLabels( Scenario s ) =>
        s.App.Build( ).Where( node => node.Key.Owner == "menu:row" ).Select( node => Assert.IsType<WidgetVisual>( node.Payload ).Label );

    private static void ClickMenuLabel( Scenario s, string label )
    {
        var row = Assert.Single( s.App.Build( ), node => node.Key.Owner == "menu:row" && node.Payload is WidgetVisual visual && visual.Label == label );
        var point = row.Bounds.Center;
        s.Press( point.X, point.Y ).Release( );
    }
}
