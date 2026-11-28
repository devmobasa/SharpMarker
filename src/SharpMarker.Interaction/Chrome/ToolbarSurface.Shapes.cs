using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// The Shapes button: one button in the Polygon button's place for the tools behind the fly-out. A click on its face picks the shape it
/// shows, and its corner arrow opens the list of them all.
/// </summary>
internal sealed partial class ToolbarSurface
{
    /// <summary>The square of the button's bottom right corner that opens the list, around the arrow painted there.</summary>
    private const float ShapesArrowSize = 18;

    /// <summary>How many of <see cref="ShapeCommands"/> the fly-out lists after its separator: what is placed rather than outlined.</summary>
    internal const int InsertCommands = 3;

    /// <summary>The tools behind the Shapes fly-out: the shapes, then redaction, the sticky note and the stamp.</summary>
    internal static readonly string[] ShapeCommands =
    [
        CommandNames.EnterRectangleMode, CommandNames.EnterEllipseMode, CommandNames.EnterTriangleMode,
        CommandNames.EnterParallelogramMode, CommandNames.EnterRhombusMode, CommandNames.EnterPolygonMode, CommandNames.EnterFreeformPolygonMode,
        CommandNames.EnterRedactionMode,
        CommandNames.EnterStickyNoteMode,
        CommandNames.EnterStampMode
    ];

    private string _lastShape = ShapeCommands[0];

    /// <summary>The shape on the button's face, which a click there picks.</summary>
    private string _faceShape = ShapeCommands[0];

    /// <summary>
    /// The button is checked while one of its tools is active and shows the one chosen last. A tool with a button of its own, as some
    /// have in Advanced, lights that button alone, so the toolbar never shows one shape twice.
    /// </summary>
    private Widget ShapesButton( )
    {
        var shapes = ShapesWithoutButtons( );
        var active = shapes.FirstOrDefault( App.IsChecked );
        var hinted = shapes.FirstOrDefault( name => IsDragHint( App.Commands.Get( name ).Id ) );
        _lastShape = active ?? _lastShape;
        _faceShape = shapes.FirstOrDefault( name => name == _lastShape ) ?? CommandNames.EnterPolygonMode;
        var icons = App.ShownToolbar.UseIcons;
        var hint = icons ? App.UiText.Toolbar.ShapesFace( App.Commands.Get( _faceShape ).Label ) : App.UiText.Toolbar.ShapesList;

        return new Toggle( WidgetIds.Shapes, WidgetCommands.ToolbarShapes, active is not null || hinted is not null )
        {
            Label = App.UiText.Toolbar.Shapes,
            Hint = hint,
            IconKey = icons ? ToolbarItems.Icon( hinted ?? _faceShape ) : null,
            Opens = true
        };
    }

    /// <summary>The fly-out's tools that no other toolbar button stands for. Polygon's button is the fly-out itself.</summary>
    private string[] ShapesWithoutButtons( )
    {
        var buttons = Shown( ToolbarCatalog.LayoutTools( App.ShownToolbar.Layout ) ).ToHashSet( );
        buttons.Remove( CommandNames.EnterPolygonMode );

        return [.. ShapeCommands.Where( name => !buttons.Contains( name ) )];
    }

    private Outcome ActivateShapes( Toggle shapes )
    {
        var bounds = Layout.Find( shapes.Id )!.Bounds;
        if ( OpensShapesList( bounds ) )
        {
            return App.OpenToolbarMenu( TokenNames.Shapes, Shown( bounds ) );
        }

        return App.ActivateToolbar( _faceShape );
    }

    /// <summary>
    /// The face picks only a shape it can pick: the keyboard has no face to aim at, text buttons show no shape, and a shape already in use
    /// or not available gains nothing from a click, so these and the corner arrow all open the list.
    /// </summary>
    private bool OpensShapesList( Rect2 bounds )
    {
        if ( ActivationPoint is not { } point || !App.ShownToolbar.UseIcons )
        {
            return true;
        }

        return IsOnShapesArrow( point, bounds ) || App.IsChecked( _faceShape ) || !App.Availability( _faceShape ).Available;
    }

    private static bool IsOnShapesArrow( Point2 point, Rect2 bounds ) =>
        point.X >= bounds.Right - ShapesArrowSize && point.Y >= bounds.Bottom - ShapesArrowSize;
}
