using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    private Outcome CycleArrowStyle( )
    {
        var selected = SelectedArrowStyles( );

        if ( selected.Length == 0 )
        {
            var arrow = State.Session.Tools.Arrow;
            var next = NextArrowStyle( arrow.Style );
            _owner.StyleView.PublishDefaults( State.Session.Tools with { Arrow = arrow with { Style = next } } );
            State.Notices.Tell( _owner.UiText.StyleNotices.ArrowStyle( next ) );

            return Outcome.Consumed;
        }

        var editable = selected
            .Where( arrow => IsEditableShape( arrow.Shape ) )
            .ToArray( );
        if ( editable.Length == 0 )
        {
            _owner.Publisher.TellRefusal( EditRefusal.AllLocked );

            return Outcome.Consumed;
        }

        var style = SelectionArrowStyle( editable );
        var edit = BeginStyleEdit( StyleTarget.Selection );
        var choice = new PropertyValue.Choice( DrawingChoices.ArrowStyleValue( style ) );
        if ( edit is null || !edit.Preview( DomainTokens.DrawingPropertyNames.ArrowStyle, choice ) )
        {
            return Outcome.Consumed;
        }

        var result = edit.Commit( );
        State.Notices.Tell( _owner.UiText.StyleNotices.ArrowStyle( style ) );

        return result;
    }

    internal bool IsEditableShape( Shape shape ) => !shape.Locked &&
        (shape.Group is null || !State.Scene.Shapes.Any( member => member.Group == shape.Group && member.Locked ));

    private (Shape Shape, ArrowStyle Style)[] SelectedArrowStyles( )
    {
        var arrows = new List<(Shape Shape, ArrowStyle Style)>( );
        foreach ( var shape in State.Scene.Shapes.Where( shape => State.Selection.Contains( shape.Id ) ) )
        {
            var value = State
                .Kinds.For( shape )
                .Properties( shape )
                .Fields.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.ArrowStyle )?.Value;

            if ( value is PropertyValue.Choice choice && DrawingChoices.ArrowStyleFromValue( choice.Value ) is { } style )
            {
                arrows.Add( (shape, style) );
            }
        }

        return [.. arrows];
    }

    /// <summary>Mixed selections agree before they step, as in Wayscriber's selection property action.</summary>
    private static ArrowStyle SelectionArrowStyle( (Shape Shape, ArrowStyle Style)[] arrows )
    {
        var first = arrows[0].Style;
        if ( arrows.Any( arrow => arrow.Style != first ) )
        {
            return first;
        }

        return NextArrowStyle( first );
    }

    private static ArrowStyle NextArrowStyle( ArrowStyle style ) => style switch
    {
        ArrowStyle.Standard => ArrowStyle.Pointy,
        ArrowStyle.Pointy => ArrowStyle.Curved,
        _ => ArrowStyle.Standard
    };

    private Outcome CycleBlurStyle( )
    {
        var redaction = State.Session.Tools.Redaction;
        var next = NextRedactionMode( redaction.Mode );
        _owner.StyleView.PublishDefaults( State.Session.Tools with { Redaction = redaction with { Mode = next } } );
        State.Notices.Tell( _owner.UiText.StyleNotices.RedactionStyle( next ) );

        return Outcome.Consumed;
    }

    private static RedactionMode NextRedactionMode( RedactionMode mode ) => mode switch
    {
        RedactionMode.Blur => RedactionMode.Pixelate,
        RedactionMode.Pixelate => RedactionMode.Secure,
        RedactionMode.Secure => RedactionMode.BlackOut,
        _ => RedactionMode.Blur
    };
}
