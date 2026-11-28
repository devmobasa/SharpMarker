using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Commands;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PaletteSource
{
    internal PalettePreview? PreparePreview( PaletteResult row )
    {
        if ( !row.Availability.Available || !RowAvailability( row.Command, row.Value ).Available )
        {
            return null;
        }

        return row.Value switch
        {
            int weight when row.Kind == PaletteKind.TextWeights =>
                PropertyPreview( DomainTokens.DrawingPropertyNames.FontWeight, new PropertyValue.Number( weight ) ),
            StampGlyph glyph => PropertyPreview( DomainTokens.DrawingPropertyNames.StampGlyph, new PropertyValue.Choice( StampChoices.Value( glyph ) ) ),
            Rgba color => PropertyPreview( DomainTokens.DrawingPropertyNames.Stroke, new PropertyValue.Color( color ) ),
            ToolPreset preset => PresetPreview( preset.Style, preset.Text ),
            PresetSlot slot => SlotPreview( slot ),
            string family when row.Kind == PaletteKind.Fonts =>
                PropertyPreview( DomainTokens.DrawingPropertyNames.FontFamily, new PropertyValue.Text( family ) ),
            string profile when row.Kind == PaletteKind.Profiles => new( ) { Profile = profile },
            UiTheme theme => new( ) { Theme = theme },
            ToolbarLayout layout => new( ) { Toolbar = state.Toolbar with { Layout = layout } },
            BadgePosition position when row.Kind == PaletteKind.ZoomPositions =>
                new( ) { Status = state.StatusBarOptions with { ZoomPillPosition = position } },
            BadgePosition position => new( ) { Status = state.StatusBarOptions with { StatusBarPosition = position } },
            InputHudPosition position => new( ) { Hud = state.InputHudOptions with { Position = position } },
            _ => null
        };
    }

    private PalettePreview SlotPreview( PresetSlot slot )
    {
        var preview = PresetPreview( slot.Style, slot.Text );

        return SelectionCount > 0 ? preview : preview with { Tools = PresetSlotSettings.ApplyTools( slot, Session.Tools ) };
    }

    private PalettePreview PresetPreview( Style style, TextStyle text )
    {
        var tools = StyleCommands.PresetTools( Session.Tools, style, text, state.Config.Drawing.HighlighterOpacity );
        var preview = SceneEdits.Restyle( Scene, state.Selection, style ).Value;

        return DrawingPreview( preview, tools );
    }

    private PalettePreview PropertyPreview( string property, PropertyValue value )
    {
        if ( property is DomainTokens.DrawingPropertyNames.FontFamily or DomainTokens.DrawingPropertyNames.FontWeight )
        {
            return TextPropertyPreview( property, value );
        }

        var tools = Session.Tools;
        var text = tools.Text;
        if ( StampGlyphOf( property, value ) is { } glyph )
        {
            tools = tools with { StampGlyph = glyph };
        }
        else if ( value is PropertyValue.Color { Value: { } color } )
        {
            tools = StyleCommands.WithBoardPen( tools, color, state.Config.Drawing.HighlighterOpacity );
        }
        else if ( value is PropertyValue.Text family )
        {
            tools = tools with { Text = text with { Family = family.Value } };
        }

        var edited = SceneEdits.Transform( Scene, state.Selection, shape => WithProperty( shape, property, value ) );

        return DrawingPreview( edited.Value, tools );
    }

    /// <summary>
    /// The shape with the property set, or as it is when it has no such property, such as a rectangle under a stamp or a redaction under a
    /// colour: applying the row leaves it as it is too.
    /// </summary>
    private Shape WithProperty( Shape shape, string property, PropertyValue value )
    {
        var kind = state.Kinds.For( shape );
        if ( !kind
                .Properties( shape )
                .Fields.Any( field => field.Id.Value == property ) )
        {
            return shape;
        }

        return kind.SetProperty( shape, new( property ), value, state.ShapeContext );
    }

    private PalettePreview DrawingPreview( Scene scene, ToolSettings tools )
    {
        var visual = new RestyleVisual( Restyled( scene ) );
        var overlay = new ScenePreview( Scene, visual.Resolve, visual: ( ) => visual, snapshot: ( ) => scene );

        return new( ) { Scene = scene, Tools = SelectionCount == 0 ? tools : null, Overlay = overlay };
    }

    /// <summary>
    /// The shapes a restyle replaced. A restyle keeps every shape in its place, so they are found by position, without a lookup built over
    /// the scene for each previewed row.
    /// </summary>
    private ImmutableDictionary<ShapeId, Shape> Restyled( Scene scene )
    {
        var changes = ImmutableDictionary.CreateBuilder<ShapeId, Shape>( );
        for ( var index = 0; index < scene.Shapes.Length; index++ )
        {
            if ( !ReferenceEquals( scene.Shapes[index], Scene.Shapes[index] ) )
            {
                changes[scene.Shapes[index].Id] = scene.Shapes[index];
            }
        }

        return changes.ToImmutable( );
    }
}
