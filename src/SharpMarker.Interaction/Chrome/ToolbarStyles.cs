using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

/// <summary>The strip and overflow use the same style controls and commit path.</summary>
internal static partial class ToolbarStyles
{
    /// <summary>
    /// A colour chip's cell: room for its 22 px square and the selection ring around it. With the strip's padding, the colour
    /// button's square and the last chip sit the same distance from the strip's edges.
    /// </summary>
    internal const float ChipWidth = 30;

    internal const float Padding = 4;

    internal static Row Create( IToolbarStylesContext app ) => app.PresentationMode switch
    {
        PresentationMode.Spotlight => Spotlight( app ),
        PresentationMode.Highlight when app.TypedShape is null => Highlight( app ),
        _ => Drawing( app )
    };

    /// <summary>The colour button's tooltip, which names the board while its colour is hard to see there.</summary>
    private static string ColorHint( IToolbarStylesContext app, string? hardToSeeOn )
    {
        if ( hardToSeeOn is null )
        {
            return app.UiText.ToolbarStyles.ColorChooseAnyColor;
        }

        return app.UiText.ToolbarStyles.ColorHardToSeeOn( hardToSeeOn );
    }

    /// <summary>The tools whose shapes can be filled, which show the Fill checkbox and which <c>toggle_fill</c> applies to.</summary>
    internal static bool Fills( Tool tool ) => tool is Tool.ShapePen or Tool.Rectangle or Tool.Ellipse or Tool.Callout or Tool.Polygon;

    private static Row Drawing( IToolbarStylesContext app )
    {
        var toolsState = app.PreviewTools ?? app.Session.Tools;
        var primary = app.TypedShape ?? (app.Selection.IsEmpty ? null : app.PrimaryShape);
        var style = primary?.Style ?? toolsState.StyleFor( toolsState.CurrentTool );
        ImmutableArray<PropertySpec>? fields = primary is null
            ? null
            : app
                .Kinds.For( primary )
                .Properties( primary ).Fields;

        var font = fields?.FirstOrDefault( item => item.Id.Value == DomainTokens.DrawingPropertyNames.FontSize )
            ?.Value as PropertyValue.Number;

        var hardToSeeOn = app.HardToSeeOn( style.Stroke );
        var styles = new Row( LocalNames.Style, [
            new Button( SurfaceNames.Picker, LocalNames.ToolbarPicker )
            {
                Label = app.UiText.ToolbarStyles.Color,
                Hint = ColorHint( app, hardToSeeOn ),
                Color = style.Stroke,
                Warning = hardToSeeOn is not null,
                PreferredWidth = 36
            },
            new Slider( WidgetIds.Width, DomainTokens.DrawingPropertyNames.Width, style.Width, toolsState.MinThickness, toolsState.MaxThickness,
                SliderCurve.Width )
            {
                Label = primary is null && toolsState.CurrentTool == Tool.Eraser ? app.UiText.ToolbarStyles.EraserSize : app.UiText.ToolbarStyles.Thickness
            },
            new Slider( LocalNames.Opacity, LocalNames.Opacity, style.Opacity, 0, 1 )
            {
                Label = app.UiText.ToolbarStyles.Opacity,
                Snap = 0.01f,
                WheelStep = 0.05f
            },
            new Slider( LocalNames.Font, LocalNames.FontSize, font?.Value ?? toolsState.Text.Size, 8, 200, SliderCurve.TextSize )
            {
                Label = app.UiText.ToolbarStyles.TextSize, WheelStep = 2
            },
            FillToggle( app, style )
        ] );

        var supported = primary is not null
            ? app
                .Kinds.For( primary )
                .Properties( primary )
                .Fields.Select( field => field.Id.Value )
                .ToHashSet( )
            : toolsState.CurrentTool switch
            {
                Tool.Redaction => new HashSet<string>( ),
                Tool.Eraser when app.EraserMode == EraserMode.Pixel => new HashSet<string> { "width" },
                Tool.Select or Tool.Eraser => new HashSet<string>( ),
                Tool.Text when app.StickyNoteArmed => new HashSet<string> { "fontSize" },
                Tool.Text => new HashSet<string> { "stroke", "opacity", "fontSize" },
                var tool when Fills( tool ) => new HashSet<string>
                {
                    "stroke",
                    "width",
                    "fill",
                    "opacity"
                },
                _ => new HashSet<string> { "stroke", "width", "opacity" }
            };

        var items = styles
            .Items.Where( item => supported.Contains( item is Slider slider ? slider.Property : item.Id == TokenNames.Picker ? "stroke" : item.Id ) )
            .ToList( );

        if ( supported.Contains( "stroke" ) && app.ShownToolbar.QuickColors )
        {

            // Wayscriber's order: the colour and its quick colours, the sliders with their values, then the options; at most 24 of them.
            items.InsertRange( items.FindIndex( item => item.Id == TokenNames.Picker ) + 1, app
                .Palettes[app.ChosenPalette]
                .Colors.Take( QuickColorSlots.ShownLimit )
                .Select( ( color, index ) => ( Widget ) new Swatch( LocalNames.Swatch + index, color )
                {
                    Look = WidgetLook.Chip,
                    Label = QuickColorLabels.Resolve( app.Palettes[app.ChosenPalette], index, app.UiText.Labels.QuickColors ) ?? color.ToHex( ),
                    Hint = SwatchHint( app, index, color, supported.Contains( "fill" ) ),
                    PreferredWidth = ChipWidth,
                    Selected = color == style.Stroke
                } ) );
        }

        if ( primary is null && PenFeel.Applies( toolsState.CurrentTool ) )
        {
            AddPenFeel( items, toolsState, app );
        }

        AddFillColor( items, style, toolsState, app );
        AddEraserControls( items, primary, toolsState, app );
        AddRedactionControls( items, primary, fields, toolsState, app );
        AddPolygonControls( items, primary, fields, toolsState, app );
        AddArrowControls( items, primary, fields, toolsState, app );
        AddCalloutControls( items, fields, toolsState, app );
        AddStampControls( items, primary, toolsState, app );
        AddNoteControls( items, primary, fields, toolsState, app );
        if ( supported.Contains( "fontSize" ) )
        {
            items.Add( new Button( LocalNames.FontFamily, CommandNames.OpenFontPicker )
            {
                Label = app.FontFamily,
                Hint = app.UiText.ToolbarStyles.FontFamilySearchInstalledFonts,
                PreferredWidth = 150,
                Opens = true
            } );
        }

        return styles with
        {
            FitContent = true,
            Panel = true,
            Padding = Padding,
            Items = [.. items.Select( item => item is Slider slider ? Compact( slider, primary, toolsState, app ) : item )]
        };
    }

    /// <summary>The Fill checkbox shows the shape <c>toggle_fill</c> flips, which may differ from the primary shape the other controls show.</summary>
    private static Toggle FillToggle( IToolbarStylesContext app, Style style ) =>
        new( WidgetIds.Fill, WidgetCommands.ToolbarFill, (app.FillShape( )?.Style ?? style).Fill is not null )
        {
            Label = app.UiText.ToolbarStyles.Fill,
            PreferredWidth = 52,
            Look = WidgetLook.Check,
            Hint = app.UiText.ToolbarStyles.FillTheShapeWithItsColour
        };

    /// <summary>
    /// Wayscriber's slider: a track and, beside it, a chip with the value. The track's tooltip says what the setting changes, as
    /// "Thickness of the next stroke you draw."; the chip's says it takes typing and the wheel.
    /// </summary>
    private static Slider Compact( Slider slider, Shape? primary, ToolSettings tools, IToolbarStylesContext app )
    {
        if ( slider.Presentation != SliderPresentation.Track )
        {
            return slider;
        }

        var target = primary is not null
            ? app.UiText.ToolbarStyles.Selection
            : tools.CurrentTool switch
            {
                Tool.Pen or Tool.ShapePen or Tool.Highlighter => app.UiText.ToolbarStyles.NextStroke,
                Tool.Text => app.UiText.ToolbarStyles.NextText,
                Tool.Redaction => app.UiText.ToolbarStyles.NextRedaction,
                Tool.Eraser => app.UiText.ToolbarStyles.EraserBrush,
                _ => app.UiText.ToolbarStyles.NextShape
            };

        var eraser = IsEraserSizeSlider( slider, primary, tools.CurrentTool );

        return slider with
        {
            Compact = true,
            PreferredWidth = Widgets.Slider.CompactWidth,
            Hint = slider.Hint ?? app.UiText.ToolbarStyles.SliderHint( slider.Label, target, eraser ),
            ValueHint = app.UiText.ToolbarStyles.ValueHint( slider.Label )
        };
    }

    private static bool IsEraserSizeSlider( Slider slider, Shape? primary, Tool tool ) =>
        slider.Id == WidgetIds.Width && primary is null && tool == Tool.Eraser;

    /// <summary>
    /// After Fill, a colour button shows the fill and opens the picker on it, as the Color button does for the outline. With Fill off
    /// it stays in place, dimmed, showing the colour that ticking Fill would use, so the checkbox never moves under the pointer.
    /// </summary>
    private static void AddFillColor( System.Collections.Generic.List<Widget> items, Style style, ToolSettings tools, IToolbarStylesContext app )
    {
        var fill = items.FindIndex( item => item.Id == WidgetIds.Fill );
        if ( fill < 0 )
        {
            return;
        }

        items.Insert( fill + 1, new Button( WidgetIds.FillColor, WidgetCommands.ToolbarFillColor )
        {
            Label = app.UiText.ToolbarStyles.FillColor,
            Hint = style.Fill is null ? app.UiText.ToolbarStyles.TickFillToChooseItsColor : app.UiText.ToolbarStyles.FillColorChooseTheFill,
            Color = style.Fill ?? tools.LastFill ?? style.Stroke,
            Enabled = style.Fill is not null,
            PreferredWidth = 36
        } );
    }

    /// <summary>
    /// Object/Pixel choice for the eraser; the pixel brush also shows its shape, round or Wayscriber's rectangle, and its width (the brush
    /// diameter, or the square's side).
    /// </summary>
    private static void AddEraserControls( System.Collections.Generic.List<Widget> items, Shape? primary, ToolSettings tools, IToolbarStylesContext app )
    {
        if ( primary is not null || tools.CurrentTool != Tool.Eraser )
        {
            return;
        }

        Widget Choice( string id, string command, bool chosen, string label, string hint, float width )
        {
            var availability = app.Availability( command );

            return new Toggle( id, command, chosen )
            {
                Look = WidgetLook.Segment,
                Label = label,
                Hint = availability.Text ?? hint,
                Enabled = availability.Available,
                PreferredWidth = width
            };
        }

        items.InsertRange( 0, [
            Choice( LocalNames.EraserObject, CommandNames.EraserModeObject, app.EraserMode == EraserMode.Object, app.UiText.ToolbarStyles.Object,
                 app.UiText.ToolbarStyles.EraseWholeObjects, 64 ),
            Choice( LocalNames.EraserPixel, CommandNames.EraserModePixel, app.EraserMode == EraserMode.Pixel, app.UiText.ToolbarStyles.Pixel,
                app.UiText.ToolbarStyles.PixelEraserHint, 56 )
        ] );

        if ( app.EraserMode != EraserMode.Pixel )
        {
            return;
        }

        items.InsertRange( 2, [
            new Spacer( LocalNames.EraserShapeGap ) { PreferredWidth = 8 },
            Choice( LocalNames.EraserRound, CommandNames.EraserShapeRound, app.EraserShape == EraserShape.Round, app.UiText.ToolbarStyles.Round,
                app.UiText.ToolbarStyles.RoundBrushHint, 60 ),
            Choice( LocalNames.EraserRectangle, CommandNames.EraserShapeRectangle, app.EraserShape == EraserShape.Rectangle,
                app.UiText.ToolbarStyles.Rectangle, app.UiText.ToolbarStyles.RectangleBrushHint, 84 )
        ] );
    }

    private static string ArrowHeadsHint( string value, IToolbarStylesContext app ) => value switch
    {
        DrawingChoices.Values.Start => app.UiText.ToolbarStyles.ArrowHeadAtTheStart,
        DrawingChoices.Values.Both => app.UiText.ToolbarStyles.ArrowHeadsAtBothEnds,
        _ => app.UiText.ToolbarStyles.ArrowHeadAtTheEnd
    };

    private static void AddArrowControls( System.Collections.Generic.List<Widget> items, Shape? primary, ImmutableArray<PropertySpec>? fields,
        ToolSettings tools, IToolbarStylesContext app )
    {
        var style = fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.ArrowStyle )
            ?.Value as PropertyValue.Choice;

        if ( style is null && (primary is not null || tools.CurrentTool != Tool.Arrow) )
        {
            return;
        }

        var chosen = style?.Value ?? DrawingChoices.ArrowStyleValue( tools.Arrow.Style );
        foreach ( var choice in DrawingChoices.ArrowStyles )
        {
            var key = choice.Value.ToLowerInvariant( );
            items.Add( new Toggle( LocalNames.ArrowStyle + key, LocalNames.WidgetCommandsArrowStyle + key, chosen == choice.Value )
            {
                Look = WidgetLook.Segment,
                Label = app.UiText.Domain.Choices[(DomainTokens.DrawingPropertyNames.ArrowStyle, choice.Value)].Caption,
                Hint = app.UiText.ToolbarStyles.ArrowHint( app.UiText.Domain.Choices[(DomainTokens.DrawingPropertyNames.ArrowStyle, choice.Value)].Caption ),
                IconKey = ProtocolNames.Arrow + key,
                PreferredWidth = 36
            } );
        }

        var heads = (fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Heads )
                        ?.Value as PropertyValue.Choice)?.Value ??
                    DrawingChoices.HeadsValue( tools.Arrow.Heads );

        // Heads are three visible choices rather than one button that cycles through them.
        items.Add( new Spacer( LocalNames.ArrowHeadsGap ) { PreferredWidth = 8 } );
        foreach ( var choice in DrawingChoices.Heads )
        {
            var key = choice.Value.ToLowerInvariant( );
            items.Add( new Toggle( LocalNames.ArrowHeads + key, LocalNames.WidgetCommandsArrowHeads + key, heads == choice.Value )
            {
                Look = WidgetLook.Segment,
                Label = app.UiText.Domain.Choices[(DomainTokens.DrawingPropertyNames.Heads, choice.Value)].Caption,
                Hint = ArrowHeadsHint( choice.Value, app ),
                PreferredWidth = 52
            } );
        }

        items.Add( new Spacer( LocalNames.ArrowNumberedGap ) { PreferredWidth = 8 } );
        items.Add( new Toggle( LocalNames.ArrowNumbered, CommandNames.ToggleNumberedArrows, tools.Arrow.Numbered )
        {
            Look = WidgetLook.Check,
            Label = app.UiText.ToolbarStyles.Numbered,
            Hint = app.UiText.ToolbarStyles.NumberFutureArrows,
            PreferredWidth = 88
        } );

        if ( tools.Arrow.Numbered )
        {
            var availability = app.Availability( CommandNames.RestartArrowLabels );
            var label = app.Scene.NextArrowLabel;
            items.Add( new Button( LocalNames.ArrowRestartLabels, CommandNames.RestartArrowLabels )
            {
                Look = WidgetLook.Pill,
                Label = app.UiText.ToolbarStyles.RestartAt1,
                Hint = availability.Text ?? app.UiText.ToolbarStyles.RestartArrow( label ),
                Enabled = availability.Available && label > 1,
                PreferredWidth = 100
            } );
        }
    }

    /// <summary>
    /// Callouts number themselves; as with numbered arrows, "Restart at 1" makes the next one 1 again. It shows with the Callout tool,
    /// even while the callout just placed is selected, and with a callout selected.
    /// </summary>
    private static void AddCalloutControls( System.Collections.Generic.List<Widget> items, ImmutableArray<PropertySpec>? fields, ToolSettings tools,
        IToolbarStylesContext app )
    {
        // A selected callout is the one kind with a radius.
        if ( tools.CurrentTool != Tool.Callout && fields?.Any( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Radius ) != true )
        {
            return;
        }

        var availability = app.Availability( CommandNames.RestartCalloutNumbers );
        var next = app.Scene.NextCallout;
        items.Add( new Button( LocalNames.CalloutRestartNumbers, CommandNames.RestartCalloutNumbers )
        {
            Look = WidgetLook.Pill,
            Label = app.UiText.ToolbarStyles.RestartAt1,
            Hint = availability.Text ?? app.UiText.ToolbarStyles.RestartCallout( next ),
            Enabled = availability.Available && next > 1,
            PreferredWidth = 100
        } );
    }

    private static void AddPolygonControls( System.Collections.Generic.List<Widget> items, Shape? primary, ImmutableArray<PropertySpec>? fields,
        ToolSettings toolsState, IToolbarStylesContext app )
    {
        var sides = fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Sides )
            ?.Value as PropertyValue.Number;

        if ( sides is not null || primary is null && toolsState is { CurrentTool: Tool.Polygon, Polygon.Kind: PolygonGeneratorKind.Regular } )
        {
            items.Add( new Slider( LocalNames.Sides, LocalNames.Sides, sides?.Value ?? toolsState.Polygon.Sides, 3, 12 )
            {
                Label = app.UiText.ToolbarStyles.Sides,
                PreferredWidth = 132,
                Snap = 1,
                WheelStep = 1
            } );
        }
    }
}

file static class LocalNames
{
    internal const string ArrowHeads = "arrow-heads-";

    internal const string ArrowHeadsGap = "arrow-heads-gap";

    internal const string ArrowNumbered = "arrow-numbered";

    internal const string ArrowNumberedGap = "arrow-numbered-gap";

    internal const string ArrowRestartLabels = "arrow-restart-labels";

    internal const string ArrowStyle = "arrow-style-";

    internal const string CalloutRestartNumbers = "callout-restart-numbers";

    internal const string EraserObject = "eraser-object";

    internal const string EraserPixel = "eraser-pixel";

    internal const string EraserRectangle = "eraser-rectangle";

    internal const string EraserRound = "eraser-round";

    internal const string EraserShapeGap = "eraser-shape-gap";

    internal const string Font = "font";

    internal const string FontFamily = "font-family";

    internal const string FontSize = "fontSize";

    internal const string Opacity = "opacity";

    internal const string Sides = "sides";

    internal const string Style = "style";

    internal const string Swatch = "swatch:";

    internal const string ToolbarPenFeel = "toolbar.pen-feel";

    internal const string ToolbarPicker = "toolbar.picker";

    internal const string WidgetCommandsArrowHeads = "arrow_heads_";

    internal const string WidgetCommandsArrowStyle = "arrow_style_";
}
