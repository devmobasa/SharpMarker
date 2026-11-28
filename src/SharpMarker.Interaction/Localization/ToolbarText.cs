namespace SharpMarker.Interaction.Localization;

/// <summary>The toolbar's groups, tooltips and layout menu.</summary>
public abstract partial class ToolbarText
{
    public abstract string Shapes { get; }

    public abstract string ShapesList { get; }

    public abstract string LockPosition { get; }

    public abstract string Restore { get; }

    public abstract string Move { get; }

    public abstract string UnpinToMoveTheToolbar { get; }

    public abstract string Layout { get; }

    public abstract string Pin { get; }

    public abstract string More { get; }

    public abstract string MoreStyles { get; }
}
