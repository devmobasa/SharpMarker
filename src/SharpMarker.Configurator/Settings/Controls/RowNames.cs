using Avalonia.Automation;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>
/// Names the controls that every row or card of a list repeats, such as Duplicate, with the row they belong to, so that a screen reader user
/// can tell them apart. The names follow the row when it is renamed; what the controls show stays as it is.
/// </summary>
internal sealed class RowNames( ControlsText text, string owner )
{
    private readonly List<(Control Control, string Label)> _controls = [];

    private string _owner = owner;

    internal T Add<T>( T control, string label ) where T : Control
    {
        _controls.Add( (control, label) );
        AutomationProperties.SetName( control, text.Named( label, _owner ) );

        return control;
    }

    internal void Rename( string owner )
    {
        _owner = owner;
        foreach ( var (control, label) in _controls )
        {
            AutomationProperties.SetName( control, text.Named( label, owner ) );
        }
    }
}
