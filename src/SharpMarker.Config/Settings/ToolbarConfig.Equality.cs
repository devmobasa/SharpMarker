namespace SharpMarker.Config;

/// <summary>
/// Toolbars are equal when every setting is equal, with the hidden and ordered items compared as lists. A generated record equality would
/// compare those arrays as instances, so the same toolbar read twice from one file would not equal itself, and a remembered toolbar would
/// be written again on every reload.
/// </summary>
public sealed partial record ToolbarConfig
{
    public bool Equals( ToolbarConfig? other ) => other is not null && HasSameSwitches( other ) && HasSameValues( other ) && HasSameItems( other );

    public override int GetHashCode( )
    {
        var hash = new HashCode( );
        hash.Add( Enabled );
        hash.Add( Visible );
        hash.Add( Pinned );
        hash.Add( ShowAtStart );
        hash.Add( IdleFade );
        hash.Add( UseIcons );
        hash.Add( ShortcutHints );
        hash.Add( QuickColors );
        hash.Add( Presets );
        hash.Add( History );
        hash.Add( StepSection );
        hash.Add( StepDelay );
        hash.Add( ShowToolPreview );
        hash.Add( ShowPresetToasts );
        hash.Add( RememberState );
        hash.Add( Layout );
        hash.Add( Display );
        hash.Add( StrokeControls );
        hash.Add( Scale );
        hash.Add( PositionX );
        hash.Add( PositionY );
        ConfigValues.AddItems( ref hash, HiddenItems );
        ConfigValues.AddItems( ref hash, ItemOrder );
        hash.Add( LayoutOverrides );

        return hash.ToHashCode( );
    }

    private bool HasSameSwitches( ToolbarConfig other ) =>
        Enabled == other.Enabled && Visible == other.Visible && Pinned == other.Pinned && ShowAtStart == other.ShowAtStart &&
        IdleFade == other.IdleFade && UseIcons == other.UseIcons && ShortcutHints == other.ShortcutHints && QuickColors == other.QuickColors &&
        Presets == other.Presets && History == other.History && StepSection == other.StepSection && StepDelay == other.StepDelay &&
        ShowToolPreview == other.ShowToolPreview && ShowPresetToasts == other.ShowPresetToasts && RememberState == other.RememberState;

    private bool HasSameValues( ToolbarConfig other ) =>
        Layout == other.Layout && Display == other.Display && StrokeControls == other.StrokeControls && Scale.Equals( other.Scale ) &&
        PositionX.Equals( other.PositionX ) && PositionY.Equals( other.PositionY );

    private bool HasSameItems( ToolbarConfig other ) =>
        ConfigValues.SameItems( HiddenItems, other.HiddenItems ) && ConfigValues.SameItems( ItemOrder, other.ItemOrder ) &&
        EqualityComparer<ToolbarLayoutOverrides?>.Default.Equals( LayoutOverrides, other.LayoutOverrides );
}
