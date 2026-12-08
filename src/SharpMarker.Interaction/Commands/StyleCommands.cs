using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    private readonly InteractionRuntime _owner;

    private readonly FontWarnings _fontWarnings;

    internal StyleCommands( InteractionRuntime owner )
    {
        _owner = owner;
        Formatting = new( owner, this );
        _fontWarnings = new( owner );
    }

    internal TextFormattingCommands Formatting { get; }

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;

    /// <summary>As Wayscriber's "Reset numbering to 1": the next callout is 1 again; the ones drawn keep their numbers.</summary>
    private Outcome RestartCalloutNumbers( ) => _owner.Publisher.CommitScene( State.Scene with { NextCallout = 1 }, "Restart callout numbers" );

    private Outcome SetKeyColor( string name ) => SetDefaultProperty( DomainTokens.DrawingPropertyNames.Stroke, new PropertyValue.Color( KeyColor( name ) ) );

    /// <summary>
    /// The thickness or the text size one step up or down. Thickness is the text size while text is the tool, and a redaction's strength
    /// while redaction is.
    /// </summary>
    private Outcome StepSize( bool fontSize, bool increase )
    {
        if ( !fontSize && _owner.StyleView.StepHighlightRadius( increase ? 1 : -1 ) is { } highlight )
        {
            return highlight;
        }

        var font = fontSize || _owner.Canvas.StyleTool == Tool.Text;
        if ( !font && _owner.Canvas.StyleTool == Tool.Redaction )
        {
            // As with the wheel, redaction's size is its strength, one step at a time like its toolbar slider.
            var strength = State.Session.Tools.Redaction.Strength + (increase ? 1 : -1);

            return SetDefaultProperty( DomainTokens.DrawingPropertyNames.Strength, new PropertyValue.Number( Math.Clamp( strength, 1, 50 ) ) );
        }

        var amount = MathF.Max( 0.5f, (State.Session.Tools.MaxThickness - State.Session.Tools.MinThickness) / 20 );
        var draftSize = _owner.TypedShape is { } typed
            ? State
                .Kinds.For( typed )
                .Properties( typed )
                .Fields.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.FontSize )
                ?.Value as PropertyValue.Number
            : null;

        var current = font
            ? draftSize?.Value ?? State.Session.Tools.Text.Size
            : State.Session.Tools.StyleFor( EraserBrush.WidthOwner( _owner.Canvas.StyleTool ) ).Width;

        var next = current + (increase ? amount : -amount);

        return SetDefaultProperty( font ? DomainTokens.DrawingPropertyNames.FontSize : DomainTokens.DrawingPropertyNames.Width,
            new PropertyValue.Number( font
                ? Math.Clamp( next, 8, 200 )
                : Math.Clamp( next, State.Session.Tools.MinThickness, State.Session.Tools.MaxThickness ) ) );
    }

    /// <summary>
    /// A colour key's colour: its slot of the quick colours shown, as Wayscriber's keys follow its quick colours, so a recoloured swatch
    /// recolours its key too. Purple keeps its own colour.
    /// </summary>
    private Rgba KeyColor( string name )
    {
        var slot = QuickColorKeys.Slot( name );
        if ( slot < 0 )
        {
            return DrawingColors.Named( name[ProtocolNames.SetColor.Length..] );
        }

        return QuickColorSlots.Keyed( State.StyleLibrary.Palettes[State.StyleLibrary.ChosenPalette], slot );
    }

    internal Outcome SetStyleValue( string name, object? value )
    {
        var selection = name.StartsWith( ProtocolNames.SetSelection, StringComparison.Ordinal );
        var suffix = name[(selection ? ProtocolNames.SetSelection.Length : ProtocolNames.SetDrawing.Length)..];
        var property = suffix switch
        {
            TokenNames.Color or ProtocolNames.StrokeColor => "stroke",
            TokenNames.Thickness => "width",
            TokenNames.Fill => "fill",
            TokenNames.Opacity => "opacity",
            ProtocolNames.FontSize => "fontSize",
            ProtocolNames.CalloutRadius => "radius",
            ProtocolNames.ArrowHeadLength => "headLength",
            ProtocolNames.ArrowHeadAngle => "headAngle",
            TokenNames.Rotation => "rotation",
            _ => suffix
        };

        var typed = value switch
        {
            PropertyValue propertyValue => propertyValue,
            Rgba color => new PropertyValue.Color( color ),
            float number => new PropertyValue.Number( number ),
            int number => new PropertyValue.Number( number ),
            string text when property == TokenNames.Text => new PropertyValue.Text( text ),
            string text when Rgba.TryParseHex( text, out var color ) => new PropertyValue.Color( color ),
            null when property is TokenNames.Fill or TokenNames.Background => new PropertyValue.Color( null ),
            _ => null
        };

        // No value, or none this command can read: the notice asks for one, whatever is selected.
        if ( typed is null )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.ChooseAValueFirst );

            return Outcome.Consumed;
        }

        return selection ? ApplyProperty( property, typed ) : SetDefaultProperty( property, typed );
    }

    internal Outcome ApplyProperty( string id, PropertyValue value )
    {
        _owner.FinishImageCrop( true );
        var applicable = State
            .Scene.Shapes.Where( shape => State.Selection.Contains( shape.Id ) &&
                                          State
                                              .Kinds.For( shape )
                                              .Properties( shape )
                                              .Fields.Any( field => field.Id.Value == id ) )
            .Select( shape => shape.Id )
            .ToArray( );

        if ( !ValidProperty( id, value, State.Scene.Shapes.Where( shape => applicable.Contains( shape.Id ) ) ) )
        {
            var reason = _owner.Publisher.TellRefusal( EditRefusal.InvalidValue );

            return Outcome.Refused( reason );
        }

        var result = SceneEdits.Transform( State.Scene, applicable, shape => applicable.Contains( shape.Id )
            ? State
                .Kinds.For( shape )
                .SetProperty( shape, new( id ), value, State.ShapeContext )
            : shape );

        var outcome = _owner.Publisher.Apply( result, "Style", warnSkippedLocks: true );
        if ( result.Success )
        {
            RememberProperty( id, value );
        }

        return outcome;
    }

    /// <summary>A property applied to the selection, kept for the next shapes; the tour sees the change itself as the scene takes it.</summary>
    internal void RememberProperty( string id, PropertyValue value )
    {
        if ( id == DomainTokens.DrawingPropertyNames.Fill && value is PropertyValue.Color { Value: { } fill } )
        {
            _owner.Publisher.Publish( State.Session with { Tools = State.Session.Tools with { LastFill = fill } } );
        }

        // Property edits repeat through the property path, so a property needs no catalogue command of its own.
        _owner.Repeat = (PropertyRepeatPrefix + id, value, Modifiers.None);
    }

    internal const string PropertyRepeatPrefix = "property:";

    /// <summary>Applies a remembered property edit to the selection, or refuses visibly when no selected object has that property.</summary>
    internal Outcome RepeatProperty( string id, PropertyValue value )
    {
        var applies = State.Scene.Shapes.Any( shape => State.Selection.Contains( shape.Id ) &&
                                                       State
                                                           .Kinds.For( shape )
                                                           .Properties( shape )
                                                           .Fields.Any( field => field.Id.Value == id ) );

        if ( !applies )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.LastPropertyEditDoesNotApply );

            return Outcome.Consumed;
        }

        return _owner
            .Canvas.FinishBend( )
            .Combine( ApplyProperty( id, value ) );
    }

    internal bool ValidProperty( string id, PropertyValue value, IEnumerable<Shape> shapes )
    {
        foreach ( var shape in shapes )
        {
            var field = State
                .Kinds.For( shape )
                .Properties( shape )
                .Fields.FirstOrDefault( field => field.Id.Value == id );

            if ( field is null ||
                 field.Value.GetType( ) != value.GetType( ) ||
                 value is PropertyValue.Number number && (!float.IsFinite( number.Value ) || number.Value < field.Minimum || number.Value > field.Maximum) ||
                 value is PropertyValue.Choice choice && !field.Choices.IsDefaultOrEmpty && !field.Choices.Any( option => option.Value == choice.Value ) ||
                 id == DomainTokens.DrawingPropertyNames.Stroke && value is PropertyValue.Color { Value: null } ||
                 value is PropertyValue.Text { Value.Length: > 10000 } ||
                 id == DomainTokens.DrawingPropertyNames.FontFamily && value is PropertyValue.Text family && string.IsNullOrWhiteSpace( family.Value ) )
            {
                return false;
            }
        }

        return true;
    }

    internal Outcome SetDefaultProperty( string id, PropertyValue value )
    {
        if ( id == DomainTokens.DrawingPropertyNames.FontSize && value is PropertyValue.Number requested && float.IsFinite( requested.Value ) )
        {
            value = new PropertyValue.Number( Math.Clamp( requested.Value, 8, 200 ) );
        }

        // The text being typed takes the property too; what it changes there counts for the tour, even if the tool's default had it already.
        var typed = _owner.Text.Active?.Snapshot;
        _owner.Text.Active?.SetProperty( id, value );
        if ( typed is not null && _owner.Text.Active?.Snapshot is { } now )
        {
            _owner.Publisher.Restyled( typed, now );
        }

        var tools = State.Session.Tools;
        if ( SetStampDefault( id, value ) )
        {
            return Outcome.Consumed;
        }

        if ( id is DomainTokens.DrawingPropertyNames.RedactionMode
            or DomainTokens.DrawingPropertyNames.RedactionArea
            or DomainTokens.DrawingPropertyNames.Strength )
        {
            if ( tools.Redaction.WithProperty( id, value ) is { } redaction )
            {
                _owner.Publisher.Publish( State.Session with { Tools = tools with { Redaction = redaction } } );
            }

            return Outcome.Consumed;
        }

        if ( id is DomainTokens.DrawingPropertyNames.ArrowStyle
            or DomainTokens.DrawingPropertyNames.Heads
            or DomainTokens.DrawingPropertyNames.Bend
            or DomainTokens.DrawingPropertyNames.HeadLength
            or DomainTokens.DrawingPropertyNames.HeadAngle )
        {
            if ( tools.Arrow.WithProperty( id, value ) is { } arrow )
            {
                _owner.Publisher.Publish( State.Session with { Tools = tools with { Arrow = arrow } } );
            }

            return Outcome.Consumed;
        }

        if ( TextFormatting.WithProperty( tools.Text, id, value ) is { } formatted )
        {
            _owner.Publisher.Publish( State.Session with { Tools = tools with { Text = formatted } } );

            return Outcome.Consumed;
        }

        if ( id == DomainTokens.DrawingPropertyNames.FontSize && value is PropertyValue.Number font && float.IsFinite( font.Value ) )
        {
            _owner.Publisher.Publish( State.Session with { Tools = tools with { Text = tools.Text with { Size = Math.Clamp( font.Value, 8, 200 ) } } } );

            return Outcome.Consumed;
        }

        if ( id == DomainTokens.DrawingPropertyNames.FontFamily && value is PropertyValue.Text family && !string.IsNullOrWhiteSpace( family.Value ) )
        {
            _owner.Publisher.Publish( State.Session with { Tools = tools with { Text = tools.Text with { Family = family.Value } } } );

            return Outcome.Consumed;
        }

        _owner.Publisher.Publish( State.Session with
        {
            Tools = tools.WithStyles( Styled( tools, id, value, State.Config.Drawing.HighlighterOpacity, _owner.Canvas.HoldsShapeDrag ) ) with
            {
                LastFill = value is PropertyValue.Color { Value: { } fill } && id == DomainTokens.DrawingPropertyNames.Fill ? fill : tools.LastFill
            }
        } );

        if ( id is DomainTokens.DrawingPropertyNames.Stroke or DomainTokens.DrawingPropertyNames.Width )
        {
            _owner.Canvas.RestyleShapeDrag( id );
            State.StyleLibrary.ForgetPreset( );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// Gives every tool the pen colour a board asks for, as choosing it from the palette does, but keeps the chosen preset and what turning it
    /// off gives back: the board chose the colour, not the user.
    /// </summary>
    internal void GiveBoardPen( Rgba color ) =>
        _owner.Publisher.Publish( State.Session with { Tools = WithBoardPen( State.Session.Tools, color, State.Config.Drawing.HighlighterOpacity ) } );

    /// <summary>The tools with every one given the pen colour a board asks for, the highlighter kept to its own look.</summary>
    internal static ToolSettings WithBoardPen( ToolSettings tools, Rgba color, float highlighterOpacity ) =>
        tools.WithStyles( Styled( tools, WidgetIds.Stroke, new PropertyValue.Color( color ), highlighterOpacity ) );

    /// <summary>The tools' styles with one property set on every tool it belongs to, and the highlighter kept to its own look.</summary>
    private static ImmutableDictionary<Tool, Style> Styled( ToolSettings tools, string id, PropertyValue value, float markerOpacity, bool shapeDrag = false )
    {
        var styles = tools.Styles.ToBuilder( );
        foreach ( var tool in styles.Keys.ToArray( ) )
        {
            if ( id == DomainTokens.DrawingPropertyNames.Width && !EraserBrush.SharesWidth( tool, shapeDrag ? Tool.Pen : tools.CurrentTool ) )
            {
                continue;
            }

            var style = styles[tool];
            styles[tool] = (id, value) switch
            {
                (DomainTokens.DrawingPropertyNames.Stroke, PropertyValue.Color { Value: { } color } ) => CalloutColor.Recolored( tool, style, color ),
                (DomainTokens.DrawingPropertyNames.Width, PropertyValue.Number width ) when float.IsFinite( width.Value ) => style with
                {
                    Width = Math.Clamp( width.Value, tools.MinThickness, tools.MaxThickness )
                },
                (DomainTokens.DrawingPropertyNames.Fill, PropertyValue.Color color ) => style with { Fill = color.Value },
                (DomainTokens.DrawingPropertyNames.Opacity, PropertyValue.Number opacity ) when float.IsFinite( opacity.Value ) => style with
                {
                    Opacity = Math.Clamp( opacity.Value, 0, 1 )
                },
                _ => style
            };
        }

        styles[Tool.Highlighter] = HighlighterLook( styles[Tool.Highlighter], styles[Tool.Pen].Width, markerOpacity );

        return styles.ToImmutable( );
    }

    /// <summary>
    /// The highlighter's own look, which a colour, width or preset given to every tool leaves it: yellow, the configured
    /// <c>drawing.highlighterOpacity</c>, and wider than the pen.
    /// </summary>
    internal static Style HighlighterLook( Style highlighter, float penWidth, float opacity ) =>
        highlighter with { Stroke = new( 255, 230, 70 ), Opacity = opacity, Width = MathF.Max( 16, 2.5f * penWidth ) };

    private Outcome ChoosePalette( )
    {
        State.StyleLibrary.ChoosePalette( (State.StyleLibrary.ChosenPalette + 1) % State.StyleLibrary.Palettes.Length );
        State.Notices.Tell( _owner.UiText.StyleNotices.Palette( State.StyleLibrary.Palettes[State.StyleLibrary.ChosenPalette].Name ) );

        return Outcome.Consumed;
    }

    /// <summary>Chooses the preset a value names, or the next one; the chosen preset named again gives back the tools from before it.</summary>
    private Outcome ChooseStylePreset( object? value )
    {
        var index = PresetIndex( value );
        if ( index < 0 )
        {
            return Outcome.Consumed;
        }

        var preset = State.StyleLibrary.Presets[index];
        var temporary = _owner.TemporaryEraser.EndChoice( restore: true );
        if ( State.StyleLibrary.ChosenPreset == preset.Id && value is Guid )
        {
            _owner.Publisher.Publish( State.Session with { Tools = State.StyleLibrary.BeforePreset ?? State.Session.Tools } );
            State.StyleLibrary.ForgetPreset( );

            return temporary.Combine( Outcome.Consumed );
        }

        State.StyleLibrary.ChoosePreset( preset.Id, State.Session.Tools );
        var tools = PresetTools( State.Session.Tools, preset.Style, preset.Text, State.Config.Drawing.HighlighterOpacity );
        _owner.Publisher.Publish( State.Session with { Tools = tools } );

        TellPreset( _owner.UiText.StyleNotices.DrawingPreset( preset.Name ) );

        return temporary.Combine( Outcome.Consumed );
    }

    /// <summary>Restyles the selection with the preset a value gives, or the chosen one, as one step that Repeat runs again.</summary>
    private Outcome ApplyStylePreset( object? value )
    {
        var temporary = _owner.TemporaryEraser.EndChoice( restore: true );
        var preset = value as ToolPreset ?? State.StyleLibrary.Presets.First( preset => preset.Id == State.StyleLibrary.ChosenPreset );
        var result = SceneEdits.Restyle( State.Scene, State.Selection, preset.Style );
        _owner.Repeat = (CommandNames.ApplyStylePreset, preset, Modifiers.None);

        return temporary.Combine( _owner.Publisher.Apply( result, "Style preset" ) );
    }

    /// <summary>The preset a value names, or the one after the chosen preset; every check of Choose style preset asks, so it copies nothing.</summary>
    private int PresetIndex( object? value ) =>
        value is Guid chosen ? IndexOfPreset( chosen ) : (IndexOfPreset( State.StyleLibrary.ChosenPreset ) + 1) % State.StyleLibrary.Presets.Length;

    private int IndexOfPreset( Guid? id )
    {
        var presets = State.StyleLibrary.Presets;
        for ( var index = 0; index < presets.Length; index++ )
        {
            if ( presets[index].Id == id )
            {
                return index;
            }
        }

        return -1;
    }
}
