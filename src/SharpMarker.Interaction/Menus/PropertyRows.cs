using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// The grouped rows of the Properties panel: Style, Text, Background, the kind's own section, Transform, Arrange, Object and
/// Presets, each only when it applies to the selection. Rows follow <see cref="PanelGrid"/>; an action that can never apply to
/// this selection is left out, and the reason an applicable one is unavailable is shown once as a muted hint.
/// </summary>
internal sealed partial class PropertyRows
{
    private static readonly ImmutableArray<string> KindFields =
        ["arrowStyle", "heads", "bend", "headLength", "headAngle", "label", "redactionMode", "redactionArea", "strength", "sides", "radius"];


    private readonly IPropertyRowsContext _app;

    private readonly float _width;

    private readonly System.Collections.Generic.List<Widget> _rows = [];

    private readonly HashSet<string> _hints = new( StringComparer.Ordinal );

    private Dictionary<string, Field> _fields = [];

    private bool _editable = true;

    private PropertyRows( IPropertyRowsContext app, float width )
    {
        _app = app;
        _width = width;
    }

    internal string Title { get; private set; } = "";

    internal string Detail { get; private set; } = "";

    internal ImmutableArray<Widget> Rows => [.. _rows];

    /// <summary>A property every selected object has, with each object's value.</summary>
    private sealed record Field( PropertySpec Spec, PropertyValue[] Values )
    {
        public bool Mixed => Values
            .Distinct( )
            .Skip( 1 )
            .Any( );

        public PropertyValue Value => Values[0];
    }
}
