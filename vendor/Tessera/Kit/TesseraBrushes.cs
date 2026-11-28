using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Tessera;

/// <summary>A status role's brushes, made once from its <see cref="StatusColors"/>.</summary>
public sealed class StatusBrushes( StatusColors colors )
{
    public IBrush Foreground { get; } = new ImmutableSolidColorBrush( colors.Foreground );

    public IBrush Fill { get; } = new ImmutableSolidColorBrush( colors.Fill );

    public IBrush Border { get; } = new ImmutableSolidColorBrush( colors.Border );
}

/// <summary>
/// One immutable brush per palette role, made once per kit, so a control's brush can be compared with the kit's by reference and
/// thousands of controls share a few brushes.
/// </summary>
public sealed class TesseraBrushes( TesseraPalette palette )
{
    public IBrush Page { get; } = Solid( palette.Page );

    public IBrush Sunken { get; } = Solid( palette.Sunken );

    public IBrush Surface { get; } = Solid( palette.Surface );

    public IBrush Raised { get; } = Solid( palette.Raised );

    public IBrush Control { get; } = Solid( palette.Control );

    public IBrush ControlHover { get; } = Solid( palette.ControlHover );

    public IBrush ControlPressed { get; } = Solid( palette.ControlPressed );

    public IBrush Input { get; } = Solid( palette.Input );

    public IBrush InputHover { get; } = Solid( palette.InputHover );

    public IBrush Text { get; } = Solid( palette.Text );

    public IBrush TextMuted { get; } = Solid( palette.TextMuted );

    public IBrush TextFaint { get; } = Solid( palette.TextFaint );

    public IBrush TextOnAccent { get; } = Solid( palette.TextOnAccent );

    public IBrush TextAccent { get; } = Solid( palette.TextAccent );

    public IBrush BorderMuted { get; } = Solid( palette.BorderMuted );

    public IBrush Border { get; } = Solid( palette.Border );

    public IBrush BorderStrong { get; } = Solid( palette.BorderStrong );

    public IBrush Accent { get; } = Solid( palette.Accent );

    public IBrush AccentHover { get; } = Solid( palette.AccentHover );

    public IBrush AccentPressed { get; } = Solid( palette.AccentPressed );

    public IBrush Focus { get; } = Solid( palette.Focus );

    public IBrush Hover { get; } = Solid( palette.Hover );

    public IBrush Pressed { get; } = Solid( palette.Pressed );

    public IBrush Selected { get; } = Solid( palette.Selected );

    public IBrush TextSelection { get; } = Solid( palette.TextSelection );

    public IBrush Track { get; } = Solid( palette.Track );

    public IBrush TrackHover { get; } = Solid( palette.TrackHover );

    public IBrush Knob { get; } = Solid( palette.Knob );

    public IBrush Scrim { get; } = Solid( palette.Scrim );

    public IBrush DangerAction { get; } = Solid( palette.DangerAction );

    public IBrush DangerActionHover { get; } = Solid( palette.DangerActionHover );

    public StatusBrushes Success { get; } = new( palette.Success );

    public StatusBrushes Warning { get; } = new( palette.Warning );

    public StatusBrushes Danger { get; } = new( palette.Danger );

    public StatusBrushes Info { get; } = new( palette.Info );

    /// <summary>The brushes of <paramref name="status"/>.</summary>
    public StatusBrushes Of( StatusRole status ) => status switch
    {
        StatusRole.Success => Success,
        StatusRole.Warning => Warning,
        StatusRole.Danger => Danger,
        _ => Info
    };

    private static IBrush Solid( Color color ) => new ImmutableSolidColorBrush( color );
}
