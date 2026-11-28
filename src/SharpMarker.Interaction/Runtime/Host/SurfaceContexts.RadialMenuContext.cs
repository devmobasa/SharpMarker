using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class RadialMenuContext
{
    internal UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    internal RadialMenuContext( InteractionRuntime owner ) => _owner = owner;

    internal Outcome? HandleForwardedShortcut( KeyEvent key ) => _owner.HandleForwardedShortcut( key );

    internal Size2 Size => _owner.State.Viewport.Size;

    internal InteractionClock Clock => _owner.State.Clock;

    private ToolSettings Tools => _owner.State.PreviewTools ?? _owner.State.Session.Tools;

    /// <summary>The tool's command, which marks its wedge; the Text tool armed for notes is the Sticky note.</summary>
    internal string? ActiveCommand => Tools.CurrentTool switch
    {
        Tool.Pen => CommandNames.EnterPenMode,
        Tool.ShapePen => CommandNames.ToggleShapePen,
        Tool.Highlighter => CommandNames.EnterHighlighterMode,
        Tool.Line => CommandNames.EnterLineMode,
        Tool.Rectangle => CommandNames.EnterRectangleMode,
        Tool.Ellipse => CommandNames.EnterEllipseMode,
        Tool.Polygon => CommandNames.EnterPolygonMode,
        Tool.Redaction => CommandNames.EnterRedactionMode,
        Tool.Arrow => CommandNames.EnterArrowMode,
        Tool.Select => CommandNames.EnterSelectMode,
        Tool.Callout => CommandNames.EnterCalloutMode,
        Tool.Stamp => CommandNames.EnterStampMode,
        Tool.Text => _owner.State.StickyNoteArmed ? CommandNames.EnterStickyNoteMode : CommandNames.EnterTextMode,
        Tool.Eraser => CommandNames.EnterObjectEraserMode,
        _ => null
    };

    internal string ToolIcon => _owner.State.StickyNoteArmed ? CommandIds.ToolStickyNote : MenuEntries.ToolIcon( Tools.CurrentTool ) ?? CommandIds.ToolPen;

    /// <summary>The colour the toolbar shows: the text being typed, the selection, or the current tool's.</summary>
    internal Rgba Color => (_owner.TypedShape ?? (_owner.State.Selection.IsEmpty ? null : _owner.State.PrimaryShape))?.Style.Stroke ??
                           Tools.StyleFor( Tools.CurrentTool ).Stroke;

    /// <summary>The chosen palette's first 24 colours, then up to six recent colours that are not among them, as Wayscriber's ring.</summary>
    internal ImmutableArray<(Rgba Color, bool Recent, string Label)> Colors
    {
        get
        {
            var palette = _owner.State.StyleLibrary.Palettes[_owner.State.StyleLibrary.ChosenPalette];
            var shown = palette.Colors
                .Take( QuickColorSlots.ShownLimit )
                .ToArray( );

            var recent = _owner
                .State.Session.RecentColors.Where( color => !shown.Contains( color ) )
                .Distinct( )
                .Take( 6 );

            var colors = ImmutableArray.CreateBuilder<(Rgba Color, bool Recent, string Label)>( );
            for ( var index = 0; index < shown.Length; index++ )
            {
                var color = shown[index];
                var label = QuickColorLabels.Resolve( palette, index, UiText.Labels.QuickColors ) ?? color.ToHex( );
                colors.Add( (color, false, label) );
            }

            foreach ( var color in recent )
            {
                colors.Add( (color, true, color.ToHex( )) );
            }

            return colors.ToImmutable( );
        }
    }

    /// <summary>The size the toolbar's style row offers for Highlight, the current tool or the selection.</summary>
    internal Widgets.Slider? SizeSlider => ToolbarStyles
        .Create( _owner.Widgets )
        .Items.OfType<Widgets.Slider>( )
        .FirstOrDefault( slider => IsSize( slider.Property ) );

    private static bool IsSize( string property ) =>
        property is HighlightRingStyle.Property or DomainTokens.DrawingPropertyNames.Width or DomainTokens.DrawingPropertyNames.FontSize
            or DomainTokens.DrawingPropertyNames.Strength;

    internal Outcome? StepHighlightRadius( int steps ) => _owner.StyleView.StepHighlightRadius( steps );

    /// <summary>A short key for a wedge, as F for the Pen; longer chords are left to help.</summary>
    internal string? Key( string command ) => _owner.Commands.Bindings( _owner.Commands.Get( command )
                                                  .Id ) is { IsDefaultOrEmpty: false } chords &&
                                              chords[0].Display.Length <= 7
        ? chords[0].Display
        : null;

    internal bool IsToggle( KeyEvent key ) => _owner
        .Commands.Matches( key )
        .Any( command => command.Name == CommandNames.ToggleRadialMenu );

    /// <summary>The menu's own key closed it, which the tips count as the key being known.</summary>
    internal void KeyUsed( ) => _owner.Onboarding.Used( _owner.Commands.Get( CommandNames.ToggleRadialMenu ), slow: false );

    internal Outcome Execute( string command ) => _owner.Execute( command, slow: true );

    internal Outcome ApplyColor( Rgba color ) => _owner.ToolbarCommands.PreviewColor( color );

    internal StyleEditSession? BeginStyleEdit( string property ) => _owner.Styles.BeginStyleEdit( property: property );

    internal void Close( ) => _owner.State.Surfaces.Remove( RadialMenuSurface.SurfaceId );

    /// <summary>Routes a key afresh, as if the closed menu had never been open: to the text being typed, a panel, or the shortcuts.</summary>
    internal Outcome Route( KeyEvent key ) => _owner.Router.Route( key );
}
