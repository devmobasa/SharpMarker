using System.Collections.Immutable;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OverlayEnglishGoldenTests
{
    private static void Properties( StringBuilder text )
    {
        var session = Session.Create( );
        foreach ( var shape in Shapes( session ) )
        {
            var document = session.Document with { Scenes = [session.Document.Active with { Shapes = [shape] }] };
            var s = Scenario.Start( session: session with { Document = document }, size: Screen )
                .Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ).Command( CommandNames.OpenSelectionProperties );
            Capture( text, shape.GetType( ).Name, s );
            var kind = s.App.State.Kinds.For( shape );
            foreach ( var field in kind.Properties( shape ).Fields )
            {
                text.AppendLine( "Property | " + field.Label );
                foreach ( var choice in field.Choices.IsDefault ? [] : field.Choices )
                {
                    text.AppendLine( "Choice | " + choice.Caption + " | " + choice.ShortCaption );
                }
            }
        }
    }

    internal static IEnumerable<Shape> Shapes( Session session )
    {
        var style = session.Tools.StyleFor( Tool.Pen );
        var placement = new Placement( new( 600, 500 ), 0 );
        Shape[] shapes =
        [
            new StrokeShape { Id = ShapeId.New( ), Style = style, Placement = placement, Points = [new( 0, 0 ), new( 100, 60 )] },
            new StrokeShape
            {
                Id = ShapeId.New( ), Style = style, Placement = placement, Points = [new( 0, 0 ), new( 100, 60 )], Kind = StrokeKind.Highlighter
            },
            new LineShape { Id = ShapeId.New( ), Style = style, Placement = placement, End = new( 100, 60 ) },
            new ArrowShape { Id = ShapeId.New( ), Style = style, Placement = placement, End = new( 100, 60 ) },
            new RectangleShape { Id = ShapeId.New( ), Style = style, Placement = placement, Size = new( 100, 60 ) },
            new EllipseShape { Id = ShapeId.New( ), Style = style, Placement = placement, Size = new( 100, 60 ) },
            new CalloutShape { Id = ShapeId.New( ), Style = style, Placement = placement, Number = 1 },
            new TextShape { Id = ShapeId.New( ), Style = style, Placement = placement, Text = "Content", TextStyle = session.Tools.Text },
            new TextShape
            {
                Id = ShapeId.New( ), Style = style, Placement = placement, Text = "Content",
                TextStyle = session.Tools.Text with { Background = new Rgba( 255, 240, 140 ) }, WrapWidth = 220
            },
            new ImageShape { Id = ShapeId.New( ), Style = style, Placement = placement, Size = new( 100, 60 ) },
            new RedactionShape { Id = ShapeId.New( ), Style = style, Placement = placement, Area = new( RedactionAreaKind.Rectangle, new( 100, 60 ) ) }
        ];
        foreach ( var shape in shapes )
        {
            yield return shape;
        }

        foreach ( var generator in Enum.GetValues<PolygonGeneratorKind>( ) )
        {
            yield return new PolygonShape
            {
                Id = ShapeId.New( ),
                Style = style,
                Placement = placement,
                Vertices = [new( 0, 0 ), new( 100, 0 ), new( 50, 60 )],
                Generator = new( generator, 3 )
            };
        }
    }
}
