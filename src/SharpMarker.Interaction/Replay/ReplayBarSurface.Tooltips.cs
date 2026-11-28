using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Replay;

/// <summary>Tooltips on the bar's buttons, which name what a button does and its key, as the toolbar's do.</summary>
internal sealed partial class ReplayBarSurface
{
    private const string TipSeparator = " · ";

    private const float TipFontSize = 12;

    private const float TipPadding = 24;

    private const float TipHeight = 28;

    private TooltipState? _tooltip;

    private TooltipState Tooltip => _tooltip ??= new( app.Clock );

    private Outcome Hovered( Point2 point )
    {
        var part = Layout.PartAt( point );
        Tooltip.Hover( part == ReplayPart.None ? null : part.ToString( ), TooltipText( part ) );

        return Outcome.Ignored;
    }

    private Outcome Left( )
    {
        Tooltip.Hover( null, null );

        return Outcome.Ignored;
    }

    private Outcome Ticked( long now )
    {
        Tooltip.Tick( now );

        return Outcome.Ignored;
    }

    /// <summary>The buttons whose labels do not say all they do. The timeline, the readout and the labelled menus have none.</summary>
    private string? TooltipText( ReplayPart part )
    {
        var text = app.UiText.Popup.Chrome;

        return part switch
        {
            ReplayPart.Play => KeyTip( ReplayKeyNames.PlayOrPause ),
            ReplayPart.Cut => KeyTip( ReplayKeyNames.Cut ),
            ReplayPart.Copy => KeyTip( ReplayKeyNames.Copy ),
            ReplayPart.Save => KeyTip( ReplayKeyNames.Save ),
            ReplayPart.Close => KeyTip( ReplayKeyNames.Close ),
            ReplayPart.Keys => KeyTip( ReplayKeyNames.Keys ),
            ReplayPart.More => text.ReplayMoreOptions,
            _ => null
        };
    }

    /// <summary>A button's tooltip is its row in the bar's list of keys, so the two always agree.</summary>
    private string KeyTip( string keys )
    {
        var row = app.UiText.Popup.Chrome.ReplayKeys.First( row => row.Keys == keys );

        return row.Action + TipSeparator + keys;
    }

    private void AddTooltip( DisplayListBuilder builder )
    {
        if ( _tooltip?.Visible is not { } tip || _tooltip.Owner is not { } owner || !Enum.TryParse<ReplayPart>( owner, out var part ) )
        {
            return;
        }

        var width = MathF.Ceiling( app.TextLayout.Layout( tip, new( FontNames.Sans, TipFontSize ), null, app.UiText.Language ).Size.Width );
        var size = new Size2( width + TipPadding, TipHeight );
        var bounds = Popover.Anchor( Layout.Bounds( part ), size, app.Size );
        builder.Add( new( new( NodeLayer.Overlay, LocalTipNames.Tooltip, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKinds.Tooltip, tip ) ) );
    }

    public long? NextDeadline( long now ) => _tooltip?.NextDeadline;
}

file static class LocalTipNames
{
    internal const string Tooltip = "replay-bar:tooltip";
}
