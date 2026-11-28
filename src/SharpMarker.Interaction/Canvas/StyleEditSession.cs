using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Text;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Canvas;

public enum StyleTarget
{
    Defaults, Selection, TypedText, Spotlight, HighlightRing
}

/// <summary>A frozen target with previews kept outside the durable session.</summary>
public sealed class StyleEditSession : IPropertyEdit
{
    private readonly StyleContext _app;

    private readonly Scene _before;

    private readonly ToolSettings _tools;

    private readonly HashSet<ShapeId> _ids;

    private readonly Dictionary<string, PropertySpec> _fields = new( StringComparer.Ordinal );

    private readonly Dictionary<string, FrozenSet<ShapeId>> _compatible = new( StringComparer.Ordinal );

    private readonly Dictionary<string, PropertySpec> _typedFields = new( StringComparer.Ordinal );

    private readonly TextSurface? _text;

    private readonly Shape? _typed;

    private (string Id, PropertyValue Value)? _property;

    private bool _finished;

    private ToolSettings? _previewTools;

    private readonly float _spotlightBefore;

    /// <summary>Told once, as the edit commits or cancels, so its owner stops holding a finished edit.</summary>
    private readonly Action<StyleEditSession> _ended;

    public bool IsActive => !_finished;

    public StyleTarget Target { get; }

    internal StyleEditSession( StyleContext app, StyleTarget target, TextSurface? text, Action<StyleEditSession> ended )
    {
        _app = app;
        _ended = ended;
        Target = target;
        _before = app.Scene;
        _tools = app.Session.Tools;
        _spotlightBefore = app.SpotlightMagnification;
        if ( target == StyleTarget.HighlightRing )
        {
            _ids = [];

            return;
        }

        var blocked = _before
            .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        var selected = app.Selection.ToHashSet( );
        var targets = _before
            .Shapes.Where( shape => selected.Contains( shape.Id ) && !shape.Locked && !blocked.Contains( shape.Group ) )
            .ToArray( );

        _ids = targets
            .Select( shape => shape.Id )
            .ToHashSet( );

        var properties = targets.SelectMany( shape => app
            .Kinds.For( shape )
            .Properties( shape )
            .Fields.Select( field => (shape.Id, Field: field) ) );

        foreach ( var group in properties.GroupBy( item => item.Field.Id.Value ) )
        {
            var fields = group
                .Select( item => item.Field )
                .ToArray( );

            var representative = fields[0];
            if ( fields.Any( field => field.Value.GetType( ) != representative.Value.GetType( ) ) )
            {
                continue;
            }

            _fields.Add( group.Key, representative with { Minimum = fields.Max( field => field.Minimum ), Maximum = fields.Min( field => field.Maximum ) } );
            _compatible.Add( group.Key, group
                .Select( item => item.Id )
                .ToFrozenSet( ) );
        }

        _text = text;
        _typed = text?.Snapshot;
        if ( _typed is not null )
        {
            foreach ( var field in app
                         .Kinds.For( _typed )
                         .Properties( _typed )
                         .Fields )
            {
                _typedFields.Add( field.Id.Value, field );
            }
        }
    }

    public bool Preview( string id, PropertyValue value )
    {
        // Family choices use the command catalogue and its interaction guard, rather than a generic slider preview.
        if ( _finished || _app.Scene.Id != _before.Id || id == DomainTokens.DrawingPropertyNames.FontFamily )
        {
            return false;
        }

        if ( Target == StyleTarget.TypedText )
        {
            if ( _text is null || _typed is null || !_typedFields.TryGetValue( id, out var field ) || !Matches( field, value ) )
            {
                return false;
            }

            _text.PreviewStyle( id, value );

            return true;
        }

        if ( Target == StyleTarget.Spotlight )
        {
            if ( id != ToolbarStyles.SpotlightProperty || value is not PropertyValue.Number number || !float.IsFinite( number.Value ) )
            {
                return false;
            }

            _app.SetSpotlightMagnification( number.Value );

            return true;
        }

        if ( Target == StyleTarget.HighlightRing )
        {
            return PreviewHighlightRadius( id, value );
        }

        if ( Target == StyleTarget.Defaults )
        {
            _previewTools = DefaultPreview( id, value );
            _app.SetPreviewTools( _previewTools );

            return _previewTools is not null;
        }

        if ( !_fields.TryGetValue( id, out var constraint ) || !Matches( constraint, value ) )
        {
            return false;
        }

        _property = (id, value);
        if ( _app.Overlay is null )
        {
            _app.SetPreview( this, new( _before, Resolve,
                visual: ( ) => _property is { } property ? new StyleVisual( _compatible[property.Id], new( property.Id ), property.Value ) : null ) );
        }

        return true;
    }

    private bool PreviewHighlightRadius( string id, PropertyValue value )
    {
        if ( id != HighlightRingStyle.Property || value is not PropertyValue.Number number || !float.IsFinite( number.Value ) )
        {
            return false;
        }

        var radius = Math.Clamp( number.Value, ClickHighlightLimits.MinimumRadius, ClickHighlightLimits.MaximumRadius );
        if ( _app.PreviewHighlightRadius( radius ) )
        {
            _property = (id, new PropertyValue.Number( radius ));
        }

        return true;
    }

    private Shape Resolve( Shape shape ) => _ids.Contains( shape.Id ) &&
                                            _property is { } property &&
                                            _compatible[property.Id]
                                                .Contains( shape.Id )
        ? _app
            .Kinds.For( shape )
            .SetProperty( shape, new( property.Id ), property.Value, _app.ShapeContext )
        : shape;

    private static bool Matches( PropertySpec field, PropertyValue value ) => value switch
    {
        PropertyValue.Number number => field.Value is PropertyValue.Number &&
                                       float.IsFinite( number.Value ) &&
                                       number.Value >= (field.Minimum ?? float.MinValue) &&
                                       number.Value <= (field.Maximum ?? float.MaxValue),
        PropertyValue.Color color => field.Value is PropertyValue.Color &&
                                     (field.Id.Value != DomainTokens.DrawingPropertyNames.Stroke || color.Value is not null),
        PropertyValue.Choice choice => field.Value is PropertyValue.Choice &&
                                       (field.Choices.IsDefaultOrEmpty || field.Choices.Any( option => option.Value == choice.Value )),
        _ => field.Value.GetType( ) == value.GetType( )
    };

    private ToolSettings? DefaultPreview( string id, PropertyValue value )
    {
        if ( id is DomainTokens.DrawingPropertyNames.RedactionMode
            or DomainTokens.DrawingPropertyNames.RedactionArea
            or DomainTokens.DrawingPropertyNames.Strength )
        {
            return _tools.Redaction.WithProperty( id, value ) is { } redaction ? _tools with { Redaction = redaction } : null;
        }

        if ( id is DomainTokens.DrawingPropertyNames.ArrowStyle
            or DomainTokens.DrawingPropertyNames.Heads
            or DomainTokens.DrawingPropertyNames.Bend
            or DomainTokens.DrawingPropertyNames.HeadLength
            or DomainTokens.DrawingPropertyNames.HeadAngle )
        {
            return _tools.Arrow.WithProperty( id, value ) is { } arrow ? _tools with { Arrow = arrow } : null;
        }

        if ( id == DomainTokens.DrawingPropertyNames.Sides &&
             value is PropertyValue.Number sides &&
             float.IsFinite( sides.Value ) &&
             sides.Value is >= 3 and <= 12 )
        {
            return _tools with { Polygon = _tools.Polygon with { Sides = ( int ) MathF.Round( sides.Value ) } };
        }

        var valid = (id, value) switch
        {
            (DomainTokens.DrawingPropertyNames.Stroke, PropertyValue.Color { Value: not null } ) or
                (DomainTokens.DrawingPropertyNames.Fill, PropertyValue.Color ) => true,
            (DomainTokens.DrawingPropertyNames.Width or DomainTokens.DrawingPropertyNames.Opacity or DomainTokens.DrawingPropertyNames.FontSize,
                PropertyValue.Number number ) => float.IsFinite( number.Value ),
            _ => false
        };

        if ( !valid )
        {
            return null;
        }

        if ( id == DomainTokens.DrawingPropertyNames.FontSize && value is PropertyValue.Number font && float.IsFinite( font.Value ) )
        {
            return _tools with { Text = _tools.Text with { Size = Math.Clamp( font.Value, 8, 200 ) } };
        }

        var styles = _tools.Styles.ToBuilder( );
        foreach ( var tool in styles.Keys.ToArray( ) )
        {
            if ( id == DomainTokens.DrawingPropertyNames.Width && !EraserBrush.SharesWidth( tool, _tools.CurrentTool ) )
            {
                continue;
            }

            var style = styles[tool];
            styles[tool] = (id, value) switch
            {
                (DomainTokens.DrawingPropertyNames.Stroke, PropertyValue.Color { Value: { } color } ) => CalloutColor.Recolored( tool, style, color ),
                (DomainTokens.DrawingPropertyNames.Fill, PropertyValue.Color color ) => style with { Fill = color.Value },
                (DomainTokens.DrawingPropertyNames.Width, PropertyValue.Number number ) when float.IsFinite( number.Value ) => style with
                {
                    Width = Math.Clamp( number.Value, _tools.MinThickness, _tools.MaxThickness )
                },
                (DomainTokens.DrawingPropertyNames.Opacity, PropertyValue.Number number ) when float.IsFinite( number.Value ) => style with
                {
                    Opacity = Math.Clamp( number.Value, 0, 1 )
                },
                _ => style
            };
        }

        styles[Tool.Highlighter] = StyleCommands.HighlighterLook( styles[Tool.Highlighter], styles[Tool.Pen].Width, _app.HighlighterOpacity );

        return _tools.WithStyles( styles.ToImmutable( ) ) with
        {
            LastFill = value is PropertyValue.Color { Value: { } fill } && id == DomainTokens.DrawingPropertyNames.Fill ? fill : _tools.LastFill
        };
    }

    public Outcome Commit( )
    {
        if ( _finished )
        {
            return Outcome.Ignored;
        }

        _finished = true;
        _ended( this );
        if ( Target == StyleTarget.Spotlight )
        {
            _app.SpotlightFeedback( );

            return Outcome.Consumed;
        }

        if ( Target == StyleTarget.HighlightRing )
        {
            return _app.CommitHighlightRadius( (_property?.Value as PropertyValue.Number)?.Value );
        }

        var hasPreview = _app.HasPreview;
        _app.SetPreviewTools( null );
        if ( Target == StyleTarget.Selection )
        {
            _app.ReleasePreview( this );
        }

        if ( Target == StyleTarget.Selection && hasPreview && _app.Scene.Id == _before.Id )
        {
            var result = _app.Apply( SceneEdits.Transform( _before, _ids, Resolve ),
                _property?.Id == DomainTokens.DrawingPropertyNames.Rotation ? "Rotate" : "Style",
                warnSkippedLocks: _property?.Id != DomainTokens.DrawingPropertyNames.Rotation );
            if ( !ReferenceEquals( _app.Scene, _before ) && _property is { } property )
            {
                _app.RememberProperty( property.Id, property.Value );
            }

            return result;
        }

        if ( Target == StyleTarget.Defaults && _previewTools is not null )
        {
            _app.PublishDefaults( _previewTools );
        }

        // Only a property of the text being typed that the edit changed counts for the tour: one chosen again at the value it had is no change.
        if ( Target == StyleTarget.TypedText && _typed is not null && _text?.Snapshot is { } typed )
        {
            _text.CommitStyle( );
            _app.Restyled( _typed, typed );
        }

        return Outcome.Consumed;
    }

    public void Cancel( )
    {
        if ( _finished )
        {
            return;
        }

        _finished = true;
        _ended( this );
        if ( Target == StyleTarget.Spotlight )
        {
            _app.SetSpotlightMagnification( _spotlightBefore );

            return;
        }

        if ( Target == StyleTarget.HighlightRing )
        {
            if ( _property is not null )
            {
                _app.CancelHighlightRadius( );
            }

            return;
        }

        _app.ReleasePreview( this );
        _app.SetPreviewTools( null );
        if ( _text is not null && _typed is not null )
        {
            _text.RestoreStyle( _typed );
        }
    }
}
