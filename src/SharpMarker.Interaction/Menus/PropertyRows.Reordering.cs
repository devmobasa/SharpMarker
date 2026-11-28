using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;
using FontNames = SharpMarker.Domain.FontNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PropertyRows
{
    private void HintUnavailable( IEnumerable<Widget> actions )
    {
        foreach ( var action in actions.Where( action => !action.Enabled ) )
        {
            Hint( action.Hint );
        }
    }

    /// <summary>
    /// A colour field with an optional link on the same line. The link shows its full name only when the hex value still fits
    /// beside the swatch; otherwise, or when <paramref name="shortLink"/> is set, it shows <paramref name="shortLabel"/> and keeps
    /// the full name as its tooltip.
    /// </summary>
    private void ColorRow( Field field, string label, Button? link = null, string shortLabel = "", bool shortLink = false )
    {
        var value = field
            .Values.Select( item => (item as PropertyValue.Color)?.Value )
            .FirstOrDefault( color => color is not null );

        var color = new ColorField( field.Spec.Id.Value, LocalNames.Color + field.Spec.Id.Value, value )
        {
            Label = label,
            Mixed = field.Mixed,
            Enabled = _editable
        };

        if ( link is null )
        {
            Add( color );

            return;
        }

        var colorText = _app.UiText.Paint.ColorValue( color.Value, color.Mixed );
        var room = _width - 4 - PanelGrid.ColorText - PanelGrid.TextInset - Measure( colorText, 12 );
        var full = Measure( link.Label, 12 ) + 8;
        var chosen = !shortLink && full <= room
            ? link with { PreferredWidth = full }
            : link with { Label = shortLabel, Hint = link.Enabled ? link.Label : link.Hint, PreferredWidth = Measure( shortLabel, 12 ) + 8 };

        Add( new Row( field.Spec.Id.Value + WidgetIds.Row, [color, chosen] ) { Packed = true, Gap = 4 } );
    }

    private Button Link( string id, string command, string label ) => new( id, command )
    {
        Label = label,
        Hint = _editable ? null : _app.UiText.Properties.TheSelectionIsLocked,
        Look = WidgetLook.Link,
        Enabled = _editable
    };

    /// <summary>Colour chips start in the value column directly under the colour they set, wrapping as needed.</summary>
    private void Chips( string id, ImmutableArray<Widget> chips )
    {
        var perRow = Math.Max( 1, ( int ) ((_width - PanelGrid.ValueColumn + PanelGrid.ChipGap) / (PanelGrid.ChipSize + PanelGrid.ChipGap)) );
        for ( var start = 0; start < chips.Length; start += perRow )
        {
            var row = chips
                .Skip( start )
                .Take( perRow )
                .Select( chip => chip with { PreferredWidth = PanelGrid.ChipSize, Look = WidgetLook.Chip } );

            Add( new Row( start == 0 ? id : id + WidgetIds.Colon + start,
                [new Spacer( id + LocalNames.Indent + start ) { PreferredWidth = PanelGrid.ValueColumn - PanelGrid.ChipGap }, .. row] )
            {
                Packed = true,
                Gap = PanelGrid.ChipGap
            } );
        }
    }

    private void Number( Field field )
    {
        var id = field.Spec.Id.Value;
        var value = (( PropertyValue.Number ) field.Value).Value;
        var tools = _app.Session.Tools;
        var minimum = id == DomainTokens.DrawingPropertyNames.Width ? tools.MinThickness : field.Spec.Minimum ?? 0;
        var maximum = id switch
        {
            DomainTokens.DrawingPropertyNames.Width => tools.MaxThickness,
            DomainTokens.DrawingPropertyNames.Label => MathF.Max( 99, value ),
            _ => field.Spec.Maximum ?? 500
        };

        Add( new Slider( id, id, value, minimum, maximum, id switch
        {
            DomainTokens.DrawingPropertyNames.Width => SliderCurve.Width,
            DomainTokens.DrawingPropertyNames.FontSize => SliderCurve.TextSize,
            _ => SliderCurve.Linear
        } )
        {
            Label = field.Spec.Label,
            Inline = true,
            Mixed = field.Mixed,
            Enabled = _editable,
            Hint = _editable ? null : _app.UiText.Properties.TheSelectionIsLocked,
            WheelStep = id switch
            {
                DomainTokens.DrawingPropertyNames.Opacity or DomainTokens.DrawingPropertyNames.Bend => 0.1f,
                DomainTokens.DrawingPropertyNames.HeadAngle => 5,
                DomainTokens.DrawingPropertyNames.Rotation or DomainTokens.DrawingPropertyNames.Sides or DomainTokens.DrawingPropertyNames.Label => 1,
                DomainTokens.DrawingPropertyNames.Width => MathF.Max( 0.5f, (tools.MaxThickness - tools.MinThickness) / 20 ),
                _ => 2
            },
            Snap = id is DomainTokens.DrawingPropertyNames.Opacity or DomainTokens.DrawingPropertyNames.Bend ? 0.01f : 1
        } );
    }

    /// <summary>A choice is a segmented control in the value column; more than three choices wrap two to a row.</summary>
    private void Choice( Field field )
    {
        var id = field.Spec.Id.Value;
        var current = field.Mixed ? null : (( PropertyValue.Choice ) field.Value).Value;
        var segments = field
            .Spec.Choices.Select( choice => Segment( id + LocalNames.Colon + choice.Id,
                LocalNames.PropertyChoice + id + WidgetCommands.Colon + choice.Value, choice.ShortCaption ?? choice.Caption,
                choice.Value == current, choice.Caption,
                id == DomainTokens.DrawingPropertyNames.ArrowStyle ? ProtocolNames.Arrow + choice.Value.ToLowerInvariant( ) : null ) )
            .ToArray( );

        Segments( id, field.Spec.Label, segments );
    }

    private void Segments( string id, string label, Widget[] segments )
    {
        var perRow = segments.Length > 3 ? 2 : segments.Length;
        for ( var start = 0; start < segments.Length; start += perRow )
        {
            Widget lead = start == 0
                ? new Caption( id + WidgetIds.Label ) { Label = label, Enabled = segments.Any( segment => segment.Enabled ) }
                : new Spacer( id + LocalNames.Indent + start );

            Add( new Row( start == 0 ? id + WidgetIds.Row : id + LocalNames.Row + start, [
                lead with { PreferredWidth = PanelGrid.ValueColumn - PanelGrid.ChipGap }, .. segments
                    .Skip( start )
                    .Take( perRow )
            ] )
            { Packed = true, Gap = PanelGrid.ChipGap } );
        }
    }

    private Toggle Segment( string id, string command, string label, bool chosen, string hint, string? icon = null ) => new( id, command, chosen )
    {
        Label = label,
        Hint = hint,
        IconKey = icon,
        Look = WidgetLook.Segment,
        Enabled = _editable || IsEraserChoice( command )
    };

    /// <summary>The eraser's mode and brush stay choosable while the selection cannot be edited.</summary>
    private static bool IsEraserChoice( string command ) => command.StartsWith( LocalNames.EraserMode, StringComparison.Ordinal ) ||
                                                            command.StartsWith( LocalNames.EraserShape, StringComparison.Ordinal );

    /// <summary>A catalogue command; its hint is the full command name for a tooltip, or the reason it is unavailable.</summary>
    private Button Command( string name, string label, WidgetLook look, string? icon = null )
    {
        var availability = _app.Availability( name );

        return new( name, name )
        {
            Label = label,
            IconKey = icon,
            Look = look,
            Enabled = availability.Available,
            Hint = !availability.Available ? availability.Text :
                look == WidgetLook.Action ? null : _app.Commands.Get( name )
                    .Label
        };
    }

    private Button Action( string name, string label, string icon ) => Command( name, label, WidgetLook.Action, icon );

    private Button Icon( string name, string icon ) => Command( name, _app.Commands.Get( name )
        .Label, WidgetLook.Icon, icon );

    private Button Pill( string name, string label ) => Command( name, label, WidgetLook.Pill );

    private void Icons( string id, Widget[] icons )
    {
        Add( new Row( id, [.. icons.Select( icon => icon with { PreferredWidth = PanelGrid.RowHeight } )] ) { Packed = true, Gap = PanelGrid.ChipGap } );
        HintUnavailable( icons );
    }

    /// <summary>Actions two to a row, in reading order; a lone last action keeps the column width.</summary>
    private void Grid( IReadOnlyList<Widget> actions )
    {
        for ( var start = 0; start < actions.Count; start += 2 )
        {
            Widget second = start + 1 < actions.Count ? actions[start + 1] : new Spacer( actions[start].Id + LocalNames.Pair );
            Add( new Row( actions[start].Id + WidgetIds.Row, [actions[start], second] ) { Packed = true, Gap = 8 } );
        }

        HintUnavailable( actions );
    }

    private float Measure( string text, float size ) => _app.ShapeContext.TextLayout.Layout( text, new( FontNames.Sans, size ), null, _app.UiText.Language )
        .Size.Width;
}

file static class LocalNames
{
    internal const string Colon = ":";

    internal const string Color = "color:";

    internal const string EraserMode = "eraser_mode_";

    internal const string EraserShape = "eraser_shape_";

    internal const string Indent = ":indent:";

    internal const string Pair = ":pair";

    internal const string PropertyChoice = "property-choice:";

    internal const string Row = "-row:";
}
