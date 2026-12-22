using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

public interface IEditSession
{
    PublicationIntent Intent { get; }

    string Label { get; }

    Outcome Update( InputEvent input );

    EditResult<Scene>? Commit( );

    void Cancel( );

    void Build( DisplayListBuilder builder, LayoutContext layout );
}

internal sealed record ToolContext( Modifiers Modifiers, Style Style, float? Pressure = null );

/// <summary>A held shape's style value, shared by its next preview and its commit; live freehand ink keeps its press style.</summary>
internal interface IShapeDragSession : IEditSession
{
    Style Style { get; set; }
}

internal static class ShapeDrag
{
    /// <summary>How far a drag goes, in screen pixels at any zoom, before it draws a shape. A hand that slips during a click stays below it.</summary>
    internal const float MinimumPixels = 3;
}

internal interface ICanvasTool
{
    Tool Id { get; }

    Claim ClaimPress( Point2 scenePoint, MouseButton button, ToolContext context );

    IEditSession? BeginGesture( Point2 scenePoint, MouseButton button, ToolContext context );
}

internal sealed record CanvasTool( Tool Id, Func<Point2, ToolContext, IEditSession?> Begin ) : ICanvasTool
{
    public Claim ClaimPress( Point2 scenePoint, MouseButton button, ToolContext context ) => button == MouseButton.Left ? Claim.Capture : Claim.None;

    public IEditSession? BeginGesture( Point2 scenePoint, MouseButton button, ToolContext context ) =>
        button == MouseButton.Left ? Begin( scenePoint, context ) : null;
}
