using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface
{
    private bool ShouldUseRestore( ToolbarConfig toolbar, Size2 size ) =>
        toolbar.Display == ToolbarDisplay.Micro || App.ChromeShrinksToolbar || size.Width < ToolbarSpacing.MinimumFullOutputWidthPixels;

    private void ArrangeRestore( Size2 size )
    {
        var restore = new Button( WidgetIds.Recover, CommandNames.FocusToolbar )
        {
            Label = App.UiText.Toolbar.Restore,
            Hint = App.UiText.Toolbar.RestoreToolbar( Shortcut( CommandNames.FocusToolbar ) )
        };

        Arrange( new Row( SurfaceNames.Toolbar, [restore] ), new( MathF.Max( 0, size.Width / 2 - 32 ), 0, size.Width / 2 + 32, 32 ) );
    }

    /// <summary>The painter insets each button plate, so spacing stays inside the original hit area.</summary>
    private ImmutableArray<Widget> Islands( System.Collections.Generic.List<Widget> strip, ToolbarConfig toolbar ) =>
    [
        .. strip
            .GroupBy( Island )
            .Select( group =>
                ( Widget ) new Row( group.Key, [.. group.Select( item => item with { PreferredWidth = ItemWidth( item, ItemWidth( toolbar ) ) } )] )
                {
                    Panel = true,
                    PreferredWidth = group.Sum( item => ItemWidth( item, ItemWidth( toolbar ) ) )
                } )
    ];

    private static StripMeasure Measure( System.Collections.Generic.List<Widget> strip, ToolbarConfig toolbar )
    {
        var measure = new StripMeasure( ItemWidth( toolbar ) );
        foreach ( var item in strip )
        {
            measure.Add( item );
        }

        return measure;
    }

    /// <summary>Takes the items <paramref name="match"/> picks out of the strip, and out of its measure.</summary>
    private static void RemoveAll( System.Collections.Generic.List<Widget> strip, StripMeasure measure, Predicate<Widget> match )
    {
        for ( var index = strip.Count - 1; index >= 0; index-- )
        {
            if ( match( strip[index] ) )
            {
                measure.Remove( strip[index] );
                strip.RemoveAt( index );
            }
        }
    }

    private static void Remove( System.Collections.Generic.List<Widget> strip, StripMeasure measure, Widget item )
    {
        if ( strip.Remove( item ) )
        {
            measure.Remove( item );
        }
    }

    /// <summary>An item's island, from its id and look alone: the commands it names have fixed ids, so it needs no catalogue lookup.</summary>
    private static string Island( Widget item ) => item.Id switch
    {
        TokenNames.Grip => ProtocolNames.GripIsland,
        TokenNames.Layout or TokenNames.Pin or CommandIds.AppExit => LocalNames.ChromeIsland,
        TokenNames.Overflow or CommandIds.InputOpenCommandPalette or CommandIds.ShareCaptureClipboardRegion => LocalNames.HistoryIsland,
        _ when item.Id.StartsWith( ProtocolNames.Toolbar, StringComparison.Ordinal ) => LocalNames.ChromeIsland,
        _ when item.Id.StartsWith( ProtocolNames.Edit, StringComparison.Ordinal ) => LocalNames.HistoryIsland,
        CommandIds.StyleChooseStylePreset => LocalNames.PresetsIsland,
        _ when IsPresetButton( item ) => LocalNames.PresetsIsland,
        _ => LocalNames.ToolsIsland
    };

    /// <summary>
    /// The strip's width as items leave it, from the items each island holds, so trimming measures each removal at once instead of
    /// grouping the whole strip again.
    /// </summary>
    private sealed class StripMeasure( float itemWidth )
    {
        private readonly Dictionary<string, int> _islands = new( StringComparer.Ordinal );

        private float _items;

        internal float Width => _items + (_islands.Count - 1) * ToolbarSpacing.IslandGapPixels;

        internal void Add( Widget item )
        {
            var island = Island( item );
            _islands[island] = _islands.GetValueOrDefault( island ) + 1;
            _items += ItemWidth( item, itemWidth );
        }

        internal void Remove( Widget item )
        {
            var island = Island( item );
            var left = _islands[island] - 1;
            if ( left == 0 )
            {
                _islands.Remove( island );
            }
            else
            {
                _islands[island] = left;
            }

            _items -= ItemWidth( item, itemWidth );
        }
    }
}

file static class LocalNames
{
    internal const string ChromeIsland = "chrome";

    internal const string HistoryIsland = "history";

    internal const string PresetsIsland = "presets";

    internal const string ToolsIsland = "tools";
}
