using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Notices;

/// <summary>
/// A tip near the top of the output, below the toolbar, naming the key for a command just run three times the long way. Got it ends
/// tips for good; a click anywhere else on it closes it, and it closes itself once it has shown for eight seconds. It takes clicks on
/// itself only, so drawing goes on, and hides under a modal panel or a chrome mode, as the tour card does; the time it is hidden for does
/// not count.
/// </summary>
internal sealed class ShortcutTipSurface( Onboarding app, CommandId command = default, DiscoveryTip? discovery = null ) : IDodging
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.ShortcutTip );

    private static readonly TimeSpan Shown = TimeSpan.FromSeconds( 8 );

    private static readonly TextStyle Font = new( FontNames.Sans, 13 );

    private const float Height = 36, ButtonWidth = 76;

    /// <summary>When the tip closes, or null while it is hidden and its time stands still.</summary>
    private long? _deadline = app.Clock.After( Shown );

    /// <summary>The time that a hidden tip still has to show for.</summary>
    private TimeSpan _remaining;

    private string? _pressed;

    internal DiscoveryTip? Discovery => discovery;

    internal string Text
    {
        get
        {
            if ( discovery is { } tip )
            {
                return app.DiscoveryMessage( tip );
            }

            var definition = app.Commands.Get( command.Value );
            if ( app.Key( definition.Name ) is { } key )
            {
                return app.UiText.Tour.Tip( key, definition.Label );
            }

            return app.UiText.Tour.PaletteTip( app.Key( CommandNames.OpenCommandPalette ) ?? "", definition.Label );
        }
    }

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.None;

    public int StackOrder => 21;

    public bool WantsKeys => false;

    private Rect2 Bounds
    {
        get
        {
            var size = app.Size;
            var width = MathF.Min( size.Width - 16, MathF.Ceiling( app.TextLayout.Layout( Text, Font, null, app.UiText.Language )
                                                        .Size.Width ) +
                                                    ButtonWidth +
                                                    40 );

            var left = MathF.Max( 8, (size.Width - width) / 2 );

            // Near the top, below the toolbar when it is there.
            var top = MathF.Round( MathF.Max( size.Height * 0.12f, app.FreeArea.Top + 8 ) );

            return new( left, top, left + width, top + Height );
        }
    }

    private Rect2 GotItBounds => new( Bounds.Right - ButtonWidth - 4, Bounds.Top + 4, Bounds.Right - 4, Bounds.Bottom - 4 );

    public bool Contains( Point2 point ) => app.TipShown && Bounds.Contains( point );

    public Rect2? Resting => app.TipShown ? Bounds : null;

    /// <summary>How far the chrome is drawn and hit from where it rests while it slides aside from a stroke.</summary>
    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && app.TipShown && tick.Timestamp >= _deadline )
        {
            app.CloseTip( );

            return Outcome.Consumed;
        }

        if ( input is InteractionCanceled or FocusChanged { Gained: false } )
        {
            _pressed = null;

            return Outcome.Ignored;
        }

        if ( input is not PointerButton { Button: MouseButton.Left } button )
        {
            return Outcome.Ignored;
        }

        var hit = GotItBounds.Contains( button.Position ) ? LocalNames.GotIt : Contains( button.Position ) ? "tip" : null;
        if ( button.Pressed )
        {
            _pressed = hit;

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = null;
        if ( pressed is not null && pressed == hit )
        {
            if ( pressed == LocalNames.GotIt )
            {
                if ( discovery is { } tip )
                {
                    app.AcknowledgeDiscovery( tip );
                }
                else
                {
                    app.Acknowledge( );
                }
            }
            else
            {
                app.CloseTip( );
            }
        }

        return Outcome.Consumed;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( !app.TipShown )
        {
            return;
        }

        var bounds = Bounds;
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutTip, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKinds.Panel, "" ) ) );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutTipLabel, 0 ), new( bounds.Left + 8, bounds.Top, GotItBounds.Left - 4, bounds.Bottom ),
            NodeSpace.Screen, new WidgetVisual( WidgetKinds.Label, Text ) ) );

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutTipGotIt, 0 ), GotItBounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.ActionButton, app.UiText.Tour.GotIt, Pressed: _pressed == LocalNames.GotIt ) { Centered = true } ) );
    }

    /// <summary>Stops the tip's time while a panel, a mode or a stroke hides it, and lets it go on once it shows again.</summary>
    public void Reflow( )
    {
        if ( !app.TipShown && _deadline is { } deadline )
        {
            var now = app.Clock.Timestamp;
            _remaining = app.Clock.Elapsed( now, Math.Max( now, deadline ) );
            _deadline = null;
        }
        else if ( app.TipShown && _deadline is null )
        {
            _deadline = app.Clock.After( _remaining );
        }
    }

    public long? NextDeadline( long now ) => _deadline;
}

file static class LocalNames
{
    internal const string GotIt = "got-it";

    internal const string ShortcutTip = "shortcut-tip";

    internal const string ShortcutTipGotIt = "shortcut-tip:got-it";

    internal const string ShortcutTipLabel = "shortcut-tip:label";
}
