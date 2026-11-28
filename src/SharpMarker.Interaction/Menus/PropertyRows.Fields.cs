using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;
using DrawingPropertyNames = SharpMarker.Interaction.Names.DrawingPropertyNames;
using FontNames = SharpMarker.Domain.FontNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PropertyRows
{
    /// <summary>Rows for the selected objects, or the eraser's settings when nothing is selected.</summary>
    internal static PropertyRows Create( IPropertyRowsContext app, IReadOnlyList<Shape> shapes, float width )
    {
        var rows = new PropertyRows( app, width );
        if ( shapes.Count == 0 )
        {
            rows.Eraser( );

            return rows;
        }

        rows.Selection( shapes );

        return rows;
    }

    private void Selection( IReadOnlyList<Shape> shapes )
    {
        _fields = CommonFields( shapes );
        var blocked = _app
            .Scene.Shapes.Where( shape => shape is { Locked: true, Group: not null } )
            .Select( shape => shape.Group )
            .ToHashSet( );

        _editable = shapes.Any( shape => !shape.Locked && !blocked.Contains( shape.Group ) );
        Header( shapes );
        if ( !_editable )
        {
            // One hint explains every disabled row; the per-row "The selection is locked" reason is not repeated.
            Hint( _app.UiText.Properties.LockedUnlockItToChangeTheseSettings );
            _hints.Add( _app.UiText.Properties.TheSelectionIsLocked );
        }

        Style( );
        Text( shapes );
        Background( );
        Kind( shapes );
        Transform( );
        Arrange( );
        ObjectActions( shapes );
        Presets( shapes );
    }

    private Dictionary<string, Field> CommonFields( IReadOnlyList<Shape> shapes )
    {
        var schemas = shapes
            .Select( shape => _app
                .Kinds.For( shape )
                .Properties( shape )
                .Fields )
            .ToArray( );

        var fields = new Dictionary<string, Field>( StringComparer.Ordinal );
        foreach ( var spec in schemas[0] )
        {
            var values = schemas
                .Select( schema => schema.FirstOrDefault( field => field.Id == spec.Id )
                    ?.Value )
                .ToArray( );

            if ( values.All( value => value is not null ) )
            {
                fields.Add( spec.Id.Value, new( _app.UiText.Domain.Property( spec ), values! ) );
            }
        }

        return fields;
    }

    private void Header( IReadOnlyList<Shape> shapes )
    {
        var names = shapes
            .Select( shape => _app.UiText.Domain.ShapeName( shape, _app.Kinds.For( shape ) ) )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        if ( shapes.Count > 1 )
        {
            Title = _app.UiText.Properties.Objects( shapes.Count );
            Detail = names.Length > 3 ? _app.UiText.Properties.Kinds( names.Length ) : string.Join( ", ", names );

            return;
        }

        var shape = shapes[0];
        var bounds = _app.Kinds.WorldBounds( shape, _app.ShapeContext );
        Title = names[0];
        Detail = SelectionDetail( shape, bounds );
    }

    private string SelectionDetail( Shape shape, Rect2 bounds )
    {
        if ( shape.Locked )
        {
            return _app.UiText.Properties.Locked;
        }

        if ( shape.Group is not null )
        {
            return _app.UiText.Properties.Grouped;
        }

        return FormattableString.Invariant( $"{MathF.Round( bounds.Width ):0} × {MathF.Round( bounds.Height ):0}" );
    }

    private void Style( )
    {
        var stroke = Get( DomainTokens.DrawingPropertyNames.Stroke );
        var width = Get( DomainTokens.DrawingPropertyNames.Width );
        var fill = Get( DomainTokens.DrawingPropertyNames.Fill );
        var opacity = Get( DomainTokens.DrawingPropertyNames.Opacity );
        if ( stroke is null && width is null && fill is null && opacity is null )
        {
            return;
        }

        Section( DrawingPropertyNames.Style, _app.UiText.Properties.Style );
        if ( stroke is not null )
        {
            ColorRow( stroke, _app.UiText.Properties.Color, null );
            var current = stroke.Mixed ? null : (stroke.Value as PropertyValue.Color)?.Value;
            Chips( DrawingPropertyNames.Colors, [
                .. _app
                    .Palettes[_app.ChosenPalette]
                    .Colors.Select( ( color, index ) =>
                        ( Widget ) new Swatch( WidgetIds.Color + index, color ) { Label = color.ToHex( ), Selected = color == current, Enabled = _editable } )
            ] );
        }

        if ( width is not null )
        {
            Number( width );
        }

        if ( fill is not null )
        {
            var filled = fill.Values.Any( value => value is PropertyValue.Color { Value: not null } );
            ColorRow( fill, _app.UiText.Properties.Fill,
                filled
                    ? Link( DrawingPropertyNames.ClearFill, CommandNames.SetSelectionFill, _app.UiText.Properties.RemoveFill )
                    : Link( DrawingPropertyNames.AddFill, WidgetCommands.ToolbarFill, _app.UiText.Properties.AddFill ),
                         filled ? _app.UiText.Properties.Remove : _app.UiText.Properties.Add );
        }

        if ( opacity is not null )
        {
            Number( opacity );
        }
    }

    private void Text( IReadOnlyList<Shape> shapes )
    {
        var size = Get( DomainTokens.DrawingPropertyNames.FontSize );
        var text = Get( DomainTokens.DrawingPropertyNames.Text );
        if ( size is null && text is null )
        {
            return;
        }

        Section( DomainTokens.DrawingPropertyNames.Text, _app.UiText.Properties.Text );
        if ( Get( DomainTokens.DrawingPropertyNames.FontFamily ) is { } family )
        {
            Grid( [
                Action( CommandNames.OpenFontPicker,
                     family.Mixed ? _app.UiText.Properties.MixedFonts : (( PropertyValue.Text ) family.Value).Value + "…", CommandIds.ToolText )
            ] );
        }

        if ( size is not null )
        {
            Number( size );
        }

        if ( Get( DomainTokens.DrawingPropertyNames.FontWeight ) is { } weight )
        {
            var label = weight.Spec.Label + " · " + (( PropertyValue.Number ) weight.Value).Value + "…";
            Grid( [Action( PaletteCommandNames.TextWeight, label, CommandIds.ToolText )] );
        }

        TextToggle( DomainTokens.DrawingPropertyNames.FontItalic, CommandNames.ToggleTextItalic );
        TextToggle( DomainTokens.DrawingPropertyNames.TextHalo, CommandNames.ToggleTextHalo );

        if ( text is not null && shapes.Count == 1 )
        {
            Grid( [Action( CommandNames.EditSelectionText, _app.UiText.Properties.EditText, CommandIds.ToolText )] );
        }
    }

    private void TextToggle( string id, string command )
    {
        if ( Get( id ) is not { } field )
        {
            return;
        }

        Grid( [new Toggle( id, command, (( PropertyValue.Toggle ) field.Value).Value )
        {
            Label = field.Spec.Label,
            Enabled = _editable
        }] );
    }

    private void Background( )
    {
        var background = Get( DomainTokens.DrawingPropertyNames.Background );
        if ( background is null )
        {
            return;
        }

        Section( DomainTokens.DrawingPropertyNames.Background, _app.UiText.Properties.Background );
        var present = background.Values.Any( value => value is PropertyValue.Color { Value: not null } );
        var next = StickyNotes.Colors.FirstOrDefault( note => note.Color == _app.NextNoteColor ) ?? StickyNotes.Colors[0];

        // The section names the background, so its links stay short and the full hex always fits beside the swatch.
        ColorRow( background, _app.UiText.Properties.Color,
            present
                ? Link( DrawingPropertyNames.ClearBackground, CommandNames.SetSelectionBackground, _app.UiText.Properties.RemoveBackground )
                : Link( DrawingPropertyNames.AddBackground, StyleCommands.NoteColorPrefix + next.Key,
                     _app.UiText.Properties.AddBackground ), present ? _app.UiText.Properties.Remove : _app.UiText.Properties.Add,
            shortLink: true );

        Chips( DrawingPropertyNames.NoteColors, [
            .. StickyNotes.Colors.Select( note =>
                ( Widget ) new Toggle( WidgetIds.Note + note.Key, StyleCommands.NoteColorPrefix + note.Key,
                    background.Values.All( value => value is PropertyValue.Color { Value: { } color } && color == note.Color ) )
                {
                    Label = _app.UiText.Labels.Colors[note.Color],
                    Hint = _app.UiText.Properties.Note( _app.UiText.Labels.Colors[note.Color] ),
                    Color = note.Color,
                    Look = WidgetLook.Chip,
                    PreferredWidth = PanelGrid.ChipSize,
                    Enabled = _editable
                } )
        ] );
    }

    /// <summary>The kind's own properties (arrow, polygon, redaction, callout) and image actions, in a section named after the kind.</summary>
    private void Kind( IReadOnlyList<Shape> shapes )
    {
        var fields = KindFields
            .Select( Get )
            .OfType<Field>( )
            .ToArray( );

        var image = shapes.Count == 1 &&
                    _app
                        .Kinds.For( shapes[0] )
                        .Capabilities.HasFlag( ShapeCapabilities.Image );

        if ( fields.Length == 0 && !image )
        {
            return;
        }

        var kinds = shapes
            .Select( shape => _app.Kinds.For( shape )
                .TypeName )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        var title = KindTitle( kinds );
        Section( DrawingPropertyNames.Kind, title );
        foreach ( var field in fields )
        {
            if ( field.Spec.Value is PropertyValue.Choice )
            {
                Choice( field );
            }
            else
            {
                Number( field );
            }

            if ( field.Spec.Id.Value == DomainTokens.DrawingPropertyNames.Label && field.Values.Any( value => value is PropertyValue.Number { Value: > 0 } ) )
            {
                var clear = Link( DrawingPropertyNames.ClearArrowLabel, CommandNames.ClearArrowLabel, _app.UiText.Properties.ClearLabel );
                Add( new Row( WidgetIds.ClearArrowLabelRow, [
                    new Spacer( WidgetIds.ClearArrowLabelIndent ) { PreferredWidth = PanelGrid.ValueColumn - PanelGrid.ChipGap },
                    clear with { PreferredWidth = Measure( clear.Label, 12 ) + 16 }
                ] )
                { Packed = true, Gap = PanelGrid.ChipGap } );
            }

            if ( field.Spec.Id.Value == DomainTokens.DrawingPropertyNames.RedactionMode &&
                 field is { Mixed: false, Value: PropertyValue.Choice { Value: var mode } } &&
                 DrawingChoices.IsVisualOnly( mode ) )
            {
                Hint( _app.UiText.Properties.VisualOnlyHint );
            }
        }

        if ( image )
        {
            Grid( [
                Action( CommandNames.CropImage, _app.UiText.Properties.CropImage, CommandIds.ImageCrop ),
                Action( CommandNames.ResetImageCrop, _app.UiText.Properties.ResetCrop, ProtocolNames.HistoryUndo ),
                Action( CommandNames.RetryImageObject, _app.UiText.Properties.RetryImage, ProtocolNames.RotateCw )
            ] );
        }
    }

    private void Transform( )
    {
        var rotation = Get( DomainTokens.DrawingPropertyNames.Rotation );
        if ( rotation is null )
        {
            return;
        }

        Section( DrawingPropertyNames.Transform, _app.UiText.Properties.Transform );
        Number( rotation );
        Icons( DrawingPropertyNames.Rotate, [
            Icon( CommandNames.RotateSelectionCounterclockwise, ProtocolNames.RotateCcw ),
            Icon( CommandNames.RotateSelectionClockwise, ProtocolNames.RotateCw ),
            Icon( CommandNames.ResetSelectionRotation, ProtocolNames.RotateReset )
        ] );
    }

    private void Arrange( )
    {
        Section( DrawingPropertyNames.Arrange, _app.UiText.Properties.Arrange );
        Icons( DrawingPropertyNames.Order, [
            Icon( CommandNames.SendSelectionToBack, ProtocolNames.ArrangeBack ), Icon( CommandNames.SendSelectionBackward, ProtocolNames.ArrangeBackward ),
            Icon( CommandNames.BringSelectionForward, ProtocolNames.ArrangeForward ), Icon( CommandNames.BringSelectionToFront, ProtocolNames.ArrangeFront )
        ] );
    }

    /// <summary>Duplicate, one Lock toggle showing the state, Group or Ungroup only when applicable, and Delete last.</summary>
    private void ObjectActions( IReadOnlyList<Shape> shapes )
    {
        Section( DrawingPropertyNames.Object, _app.UiText.Properties.Object );
        var locked = shapes.All( shape => shape.Locked );
        var actions = new System.Collections.Generic.List<Widget>
        {
            Action( CommandNames.DuplicateSelected, _app.UiText.Properties.Duplicate, ProtocolNames.PickerCopy ),
            new Toggle( WidgetIds.Lock, locked ? CommandNames.UnlockSelection : CommandNames.LockSelection, locked )
            {
                Label = locked ? _app.UiText.Properties.Locked : _app.UiText.Properties.Lock,
                IconKey = locked ? ProtocolNames.ObjectLock : ProtocolNames.ObjectUnlock,
                Look = WidgetLook.Action,
                Hint = locked ? _app.UiText.Properties.UnlockSelection : _app.UiText.Properties.LockSelection
            }
        };

        foreach ( var (command, label, icon) in new[]
                 {
                     (CommandNames.GroupSelection, _app.UiText.Properties.Group, ProtocolNames.ObjectGroup),
                     (CommandNames.UngroupSelection, _app.UiText.Properties.Ungroup, ProtocolNames.ObjectUngroup)
                 } )
        {
            if ( _app.Availability( command )
                .Available )
            {
                actions.Add( Action( command, label, icon ) );
            }
        }

        actions.Add( Action( CommandNames.DeleteSelected, _app.UiText.Properties.Delete, "clear" ) with { Destructive = true } );
        Grid( actions );
    }

    private void Presets( IReadOnlyList<Shape> shapes )
    {
        if ( !shapes.Any( shape => _app
                .Kinds.For( shape )
                .Capabilities.HasFlag( ShapeCapabilities.Recolor ) ) )
        {
            return;
        }

        Section( DrawingPropertyNames.Presets, _app.UiText.Properties.Presets );
        var pills = new[]
        {
            Pill( CommandNames.ChooseStylePreset, _app.UiText.Properties.NextPreset ), Pill( CommandNames.ApplyStylePreset, _app.UiText.Properties.Apply ),
            Pill( CommandNames.SaveStylePreset, _app.UiText.Properties.Save ),
            Pill( CommandNames.ChoosePalette,
                 _app.UiText.Properties.Palette ) with { Hint = _app.UiText.Properties.NextColorPalette( _app.Palettes[_app.ChosenPalette].Name ) }
        };

        var widths = pills
            .Select( pill => Measure( pill.Label, 12 ) + 20 )
            .ToArray( );

        var fits = widths.Sum( ) + 6 * (pills.Length - 1) <= _width;
        Add( new Row( WidgetIds.Presets, [.. pills.Select( ( pill, index ) => pill with { PreferredWidth = fits ? widths[index] : null } )] )
        {
            Packed = true,
            Gap = 6
        } );

        HintUnavailable( pills );
    }

    /// <summary>With nothing selected, the eraser tool's own settings: its mode and, for the pixel brush, its shape and width.</summary>
    private void Eraser( )
    {
        Title = UiLabels.ToolName( Tool.Eraser, _app.UiText.Labels, _app.EraserMode );
        Detail = _app.UiText.Properties.ToolSettings;
        Section( DrawingPropertyNames.Eraser, _app.UiText.Properties.Eraser );
        Segments( DrawingPropertyNames.EraserMode, _app.UiText.Properties.Mode, [
            Segment( DrawingPropertyNames.EraserModeObject, CommandNames.EraserModeObject, _app.UiText.Properties.Object,
                 _app.IsChecked( CommandNames.EraserModeObject ),
                _app.UiText.Properties.EraseWholeObjects ),
            Segment( DrawingPropertyNames.EraserModePixel, CommandNames.EraserModePixel, _app.UiText.Properties.Pixel,
                 _app.IsChecked( CommandNames.EraserModePixel ),
                _app.UiText.Properties.PixelEraserHint )
        ] );

        if ( _app.EraserMode == EraserMode.Pixel )
        {
            Segments( DrawingPropertyNames.EraserShape, _app.UiText.Properties.Brush, [
                Segment( DrawingPropertyNames.EraserShapeRound, CommandNames.EraserShapeRound, _app.UiText.Properties.Round,
                    _app.IsChecked( CommandNames.EraserShapeRound ), _app.UiText.Properties.RoundBrushHint ),
                Segment( DrawingPropertyNames.EraserShapeRectangle, CommandNames.EraserShapeRectangle, _app.UiText.Properties.Rectangle,
                    _app.IsChecked( CommandNames.EraserShapeRectangle ), _app.UiText.Properties.RectangleBrushHint )
            ] );

            var tools = _app.Session.Tools;
            Add( new Slider( WidgetIds.Width, DomainTokens.DrawingPropertyNames.Width, tools.StyleFor( Tool.Eraser )
                .Width, tools.MinThickness, tools.MaxThickness, SliderCurve.Width )
            {
                Label = _app.UiText.Properties.Width,
                Inline = true,
                WheelStep = MathF.Max( 0.5f, (tools.MaxThickness - tools.MinThickness) / 20 ),
                Snap = 1
            } );
        }
    }

    private Field? Get( string id ) => _fields.GetValueOrDefault( id );

    private void Add( Widget row, float height = PanelGrid.RowHeight ) => _rows.Add( row with { PreferredHeight = height } );

    private string KindTitle( IReadOnlyList<string> kinds )
    {
        if ( kinds.Count != 1 )
        {
            return _app.UiText.Properties.Shape;
        }

        return _app.UiText.Domain.ShapeNames.GetValueOrDefault( kinds[0], kinds[0] );
    }

    private void Section( string id, string title ) =>
        Add( new SectionHeader( WidgetIds.Section + id ) { Label = title.ToUpperInvariant( ) }, PanelGrid.SectionHeight );

    /// <summary>A muted hint, shown once per panel and sized to its wrapped lines.</summary>
    private void Hint( string? text )
    {
        if ( text is null || !_hints.Add( text ) )
        {
            return;
        }

        var lines = _app.ShapeContext.TextLayout.Layout( text, new( FontNames.Sans, 11 ), _width - 2 * PanelGrid.TextInset, _app.UiText.Language ).Lines.Length;

        var height = MathF.Ceiling( (Math.Max( 1, lines ) * 14 + 10) / 8f ) * 8;
        Add( new Caption( WidgetIds.Hint + _hints.Count ) { Label = text, Muted = true }, height );
    }
}
