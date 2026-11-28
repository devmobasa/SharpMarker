using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Widgets;

/// <summary>Preserves each production widget surface's need list through the shared widget engine.</summary>
internal abstract class WidgetSurface<TContext>( TContext app, string id, Widget root, Rect2 bounds, bool modal = false )
    : WidgetSurface( app, id, root, bounds, modal ) where TContext : IWidgetSurfaceContext
{
    // Initialize before the widget engine arranges its root and calls the surface's virtual layout members.
    protected readonly TContext App = app;
}
