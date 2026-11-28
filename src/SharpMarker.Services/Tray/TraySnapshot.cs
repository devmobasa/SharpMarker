using System.Collections.Immutable;

namespace SharpMarker.Services.Tray;

/// <summary>The icon's presentation state. Drawing is passthrough with drawing taking input back.</summary>
public enum TrayIconState
{
    Hidden, Shown, Passthrough, Frozen, Drawing
}

public sealed record TrayAction( string Command, object? Value = null );

/// <param name="Separator">A divider line between groups of items; it has no label or action.</param>
public sealed record TrayMenuItem(
    int Id,
    string Label,
    TrayAction? Action = null,
    bool Enabled = true,
    bool? Checked = null,
    bool Radio = false,
    ImmutableArray<TrayMenuItem> Children = default,
    bool Separator = false );

/// <summary>An immutable owner-thread publication; the bus thread never reads the interaction model.</summary>
public sealed record TraySnapshot( TrayIconState State, string Description, ImmutableArray<TrayMenuItem> Items )
{
    public TrayMenuItem Root => new( 0, "", Children: Items );

    public IEnumerable<TrayMenuItem> All => Flatten( Root );

    public bool SameAs( TraySnapshot other ) => State == other.State &&
                                                Description == other.Description &&
                                                All
                                                    .Select( item => item with { Children = default } )
                                                    .SequenceEqual( other.All.Select( item => item with { Children = default } ) );

    private static IEnumerable<TrayMenuItem> Flatten( TrayMenuItem item )
    {
        yield return item;
        if ( !item.Children.IsDefaultOrEmpty )
        {
            foreach ( var child in item.Children.SelectMany( Flatten ) )
            {
                yield return child;
            }
        }
    }
}

internal sealed record TrayPublication( TraySnapshot Snapshot, uint Revision );
