using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// While passthrough is on, a chip says where input goes and is the overlay's own way out: while clicks reach the desktop
/// it is the only part of the overlay that takes input, and the keyboard is the desktop's. Its main button draws, or passes input through
/// again while drawing; its × ends passthrough.
/// </summary>
internal sealed class PassthroughChipSurface( IPassthroughChipContext app, QuestionChip question ) : ISurface
{
    internal const string Name = "passthrough-chip";

    private const int Main = 1;

    private const int Close = 2;

    private int _pressed;

    private DisplayNode[] _nodes = [];

    private (PassthroughLayout Layout, int Pressed, DrawRequest Drawing, string Language) _built;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.None;

    /// <summary>
    /// Above the notices, chips and toasts that may share the top of the output, so none of them takes the clicks meant for the chip. A modal
    /// surface, which would sit higher, ends passthrough, apart from the drawing surfaces.
    /// </summary>
    public int StackOrder => 26;

    public bool WantsKeys => false;

    /// <summary>The label, the main button and ×. A chip too narrow for the label has only the buttons.</summary>
    private static Rect2 Part( Rect2 chip, int index ) => index switch
    {
        Close => new( chip.Right - 36, chip.Top + 4, chip.Right - 4, chip.Bottom - 4 ),
        Main when chip.Width < 220 => new( chip.Left + 4, chip.Top + 4, chip.Right - 40, chip.Bottom - 4 ),
        Main => new( chip.Right - 136, chip.Top + 4, chip.Right - 40, chip.Bottom - 4 ),
        _ => new( chip.Left + 4, chip.Top + 2, chip.Right - 140, chip.Bottom - 2 )
    };

    /// <summary>The chip where <see cref="PassthroughLayout"/> puts it; none while it is hidden.</summary>
    private Rect2? Chip
    {
        get
        {
            if ( question.View is not null )
            {
                return question.Bounds( app.Size );
            }

            return app.Passthrough ? app.PassthroughLayout.Chip : null;
        }
    }

    public bool Contains( Point2 point ) => Chip?.Contains( point ) == true;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is InteractionCanceled or FocusChanged { Gained: false } )
        {
            _pressed = 0;
            question.Release( );

            return Outcome.Ignored;
        }

        if ( input is not PointerButton { Button: MouseButton.Left } button || Chip is not { } chip )
        {
            return Outcome.Ignored;
        }

        if ( question.View is not null )
        {
            _pressed = 0;
            question.Press( chip, button.Position, button.Pressed );

            return Outcome.Consumed;
        }

        // Apart from ×, the whole chip is the main button: until it is used, it is all the overlay offers.
        var part = !chip.Contains( button.Position ) ? 0 :
            Part( chip, Close )
                .Contains( button.Position ) ? Close : Main;

        if ( button.Pressed )
        {
            _pressed = part;

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = 0;

        return pressed == 0 || pressed != part
            ? Outcome.Consumed
            : app.Execute( part == Close ? CommandNames.TogglePassthrough : CommandNames.PassthroughDrawToggle );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( question.View is not null )
        {
            question.Build( builder, layout.Viewport, app.UiText );

            return;
        }

        if ( question.ChipOnly || !app.Passthrough || app.PassthroughLayout is not { Chip: { } chip } shownLayout )
        {
            return;
        }

        var shown = (Layout: shownLayout, Pressed: _pressed, app.Drawing, app.UiText.Language);
        if ( _nodes.Length == 0 || shown != _built )
        {
            _built = shown;
            _nodes = Nodes( chip, shownLayout.Compact, shown.Drawing );
        }

        foreach ( var node in _nodes )
        {
            builder.Add( node );
        }
    }

    /// <summary>What the chip says: where input goes now, and what its main button does.</summary>
    private (string Label, string Button) Texts( DrawRequest drawing, bool compact = false ) => compact
        ? ("", drawing == DrawRequest.Off ? app.UiText.Passthrough.Draw : app.UiText.Passthrough.Pass)
        : drawing switch
        {
            DrawRequest.Sticky => (app.UiText.Passthrough.Drawing, app.UiText.Passthrough.PassThrough),
            DrawRequest.Held => (app.UiText.Passthrough.DrawingHeld, app.UiText.Passthrough.PassThrough),
            DrawRequest.OneStroke => (app.UiText.Passthrough.DrawingOneStroke, app.UiText.Passthrough.PassThrough),
            _ => (app.UiText.Passthrough.ClicksReachTheDesktop, app.UiText.Passthrough.Draw)
        };

    private DisplayNode[] Nodes( Rect2 chip, bool compact, DrawRequest drawing )
    {
        DisplayNode Node( string key, Rect2 bounds, WidgetVisual visual ) =>
            new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, visual with { Centered = true } );

        var (label, button) = Texts( drawing, compact );
        var main = Node( Name + LocalNames.Draw, Part( chip, Main ), new( WidgetKinds.ActionButton, button, Pressed: _pressed == Main ) );
        var close = Node( Name + LocalNames.Close, Part( chip, Close ), new( WidgetKinds.ActionButton, "×", Pressed: _pressed == Close ) );

        return chip.Width < 220
            ? [Node( Name, chip, new( WidgetKinds.Panel, "" ) ), main, close]
            :
            [
                Node( Name, chip, new( WidgetKinds.Panel, "" ) ),
                Node( Name + LocalNames.Label, Part( chip, 0 ), new( WidgetKinds.Label, label ) ),
                main,
                close
            ];
    }

    public long? NextDeadline( long now ) => question.NextDeadline( now );
}

file static class LocalNames
{
    internal const string Close = ":close";

    internal const string Draw = ":draw";

    internal const string Label = ":label";
}
