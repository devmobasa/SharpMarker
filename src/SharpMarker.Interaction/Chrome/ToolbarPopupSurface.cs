using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface : WidgetSurface<IToolbarPopupContext>
{
    private string _pane;

    private readonly Rect2 _anchor;

    private readonly float _openingScale;

    private float _lastScale;

    /// <summary>A context popup of its own, including chrome right-click menus, so Escape closes it rather than returning to More.</summary>
    private readonly bool _standalone;

    /// <param name="standalone">A popup of its own, as from a status segment: titled by its pane, and Escape closes it.</param>
    public ToolbarPopupSurface( IToolbarPopupContext app, string pane, Rect2 anchor, bool standalone = false ) : base( app, LocalNames.ToolbarPopup,
        new Column( WidgetIds.Popup, [] ), default, true )
    {
        _openingScale = app.Toolbar.Scale;
        _pane = pane;
        app.NoteToolbarPane( pane );
        _anchor = anchor;
        _standalone = standalone;
        Refresh( );
    }

    protected override NodeLayer PaintLayer => _standalone ? NodeLayer.Overlay : NodeLayer.Chrome;

    protected override string? FooterText
    {
        get
        {
            if ( _pane == ChromeMenuNames.ReplayKeys )
            {
                return App.UiText.Popup.FooterEscape;
            }

            return _standalone ? App.UiText.Popup.FooterClose : App.UiText.Popup.FooterBack;
        }
    }

    public override SurfaceTraits Traits => base.Traits | SurfaceTraits.Context | SurfaceTraits.ClosesOnLanguageChange;

    public override string CommandRefusal( UiText text )
    {
        if ( _pane == TokenNames.Overflow )
        {
            return text.Popup.CloseMoreFirst;
        }

        return text.Popup.ClosePanel( PaneCaption( _pane, text ) );
    }

    protected override bool RebindsShortcuts => true;

    private Size2 _lastSize;

    private CommandCatalog? _lastCommands;

    private PresentationConfig? _lastStatusOptions;

    private bool _lastPresetToasts;

    private InputHudPosition _lastHudPlace;

    private Session? _lastSession;

    private System.Collections.Immutable.ImmutableArray<ShapeId> _lastSelection;

    private Shape? _lastTyped;

    private ToolSettings? _lastPreview;

    private (EraserMode Mode, EraserShape Shape) _lastEraser;

    private (bool Armed, Rgba Color) _lastNote;

    private (PresentationMode Mode, float Magnification, float ClickRadius, bool Frozen) _lastPresentation;

    private System.Collections.Immutable.ImmutableArray<ColorPalette> _lastPalettes;

    /// <summary>Whether Presenter mode's lock refused the tool commands when the rows were built; any pane can show them.</summary>
    private bool _lastLocked;

    private string? _arrangedPane;

    /// <summary>The row ids of the arranged list, so a drag can tell which rows scrolled out above the visible ones.</summary>
    private System.Collections.Generic.List<string> _rows = [];

    /// <summary>The Customize item whose handle is being dragged, and the place in its group it would land.</summary>
    private string? _drag;

    private int _dropIndex;

    /// <summary>A slider dragged in the toolbar's own menu sizes the toolbar, and one in Canvas sets the step pace; others edit the style.</summary>
    protected override IPropertyEdit? BeginEdit( string property ) => _pane switch
    {
        ChromeMenuNames.Toolbar => new ToolbarSizeEdit( App ),
        TokenNames.Canvas => new PaceEdit( this ),
        _ => base.BeginEdit( property )
    };
}

file static class LocalNames
{
    internal const string ToolbarPopup = "toolbar-popup";
}
