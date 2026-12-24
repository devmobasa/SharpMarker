using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface : WidgetSurface<IToolbarContext>
{
    public ToolbarSurface( IToolbarContext app ) : base( app, SurfaceNames.Toolbar, new Row( SurfaceNames.Toolbar, [] ), default )
    {
        _fade = new( app.Clock, ( ) => app.MotionReduced );
        Refresh( );
    }

    private readonly ToolbarFade _fade;

    /// <summary>The Restore button or no toolbar at all, which never dims.</summary>
    private bool _reduced;

    /// <summary>The opacity this frame is built at.</summary>
    private float _opacity = 1;

    protected override float Opacity => _opacity;

    public override SurfaceTraits Traits => base.Traits | SurfaceTraits.Chrome | SurfaceTraits.Permanent;

    public override float CoordinateScale => App.Toolbar.Scale;

    protected override bool RebindsShortcuts => true;

    /// <summary>
    /// What keeps the toolbar from dimming when idle: the setting off, the toolbar reduced to its Restore button, the pointer anywhere in
    /// its bounds, the gaps between its islands included, the keyboard on it, or a menu it opened.
    /// </summary>
    private bool Held => !App.Toolbar.IdleFade ||
                         _reduced ||
                         App.Pointer is { } pointer &&
                         ScreenBounds
                             .Translate( Shift )
                             .Contains( pointer ) ||
                         WantsKeys ||
                         App.ToolbarMenuOpen;

    /// <summary>The session, tools, selection and chrome revisions the toolbar was built at.</summary>
    private (long Session, long Tools, long Selection, long Chrome) _lastState;

    /// <summary>The toolbar revision it was built at, kept apart so that a drag keeps the place it moves to without a rebuild.</summary>
    private long _lastToolbar = -1;

    /// <summary>The toolbar's settings it was built with, whose layout a rebuild slides from.</summary>
    private ToolbarConfig? _lastConfig;

    private bool _lastHoldHints;

    /// <summary>The size the saved position places: the icon row's width and the full two-row height, with the margins.</summary>
    private Size2 _anchor;

    protected override Size2 DragExtent => _anchor;

    private Size2 _lastSize;

    private (Style Style, TextStyle TextStyle)? _lastTyped;

    private (bool Busy, bool Gesture, PresentationMode Mode, bool Frozen, bool PenFeel, float ClickRadius) _lastActivity;

    private bool _pointerInside;

    protected override Rgba? PaintedColor => PaintedStyle( ).Stroke;

    protected override Rgba? PaintedFill => PaintedStyle( ).Fill;

    /// <summary>
    /// The background the Note color button shows between rebuilds: the note's as the picker previews it, else the next note's. Only a
    /// shown button asks.
    /// </summary>
    protected override Rgba? PaintedBackground
    {
        get
        {
            if ( !Shows( WidgetIds.BackgroundColor ) )
            {
                return null;
            }

            var primary = App.TypedShape ?? (App.Selection.IsEmpty ? null : App.PrimaryShape);
            if ( primary is null )
            {
                return App.PreviewNoteColor ?? App.NextNoteColor;
            }

            return NoteBackground( primary );
        }
    }

    private Rgba? NoteBackground( Shape note ) => (App
        .Kinds.For( note )
        .Properties( note )
        .Fields.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Background )
        ?.Value as PropertyValue.Color)?.Value;

    /// <summary>The style the colour buttons show between rebuilds: the selection's, or the tools' as the picker previews them.</summary>
    private Style PaintedStyle( )
    {
        var primary = App.TypedShape ?? (App.Selection.IsEmpty ? null : App.PrimaryShape);
        if ( primary is not null )
        {
            return primary.Style;
        }

        var tools = App.PreviewTools ?? App.Session.Tools;

        return tools.StyleFor( tools.CurrentTool );
    }
}
