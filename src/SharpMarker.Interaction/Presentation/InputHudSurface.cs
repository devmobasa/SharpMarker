using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// Shows the input HUD's chips in a row at the configured place: centred or at a side, above the status line or below the toolbar. It passes
/// left clicks and keys to what lies beneath; right-click on the chips opens quick options.
/// </summary>
internal sealed class InputHudSurface( IInputHudContext app ) : IDodging
{
    internal const string Name = "input-hud";

    private const float Gap = 8;

    private const float Margin = 16;

    private TextStyle _font = new( FontNames.Sans, InputHudLimits.DefaultFontSize );

    private float Height => PresentationGeometry.HudChipHeight( app.InputHudConfig.FontSize );

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.Chrome | SurfaceTraits.Permanent;

    public int StackOrder => 27;

    public bool WantsKeys => false;

    public bool Contains( Point2 point ) => false;

    private bool IsMenuTarget( Point2 point ) => Resting is { } bounds && app.InputHud.Showing && bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button == MouseButton.Right && IsMenuTarget( point ) ? Claim.Consume : Claim.None;

    /// <summary>The row of chips as last laid out, which slides aside from a stroke; none while no chip shows.</summary>
    public Rect2? Resting { get; private set; }

    /// <summary>How far the chips are drawn from where they rest while they slide aside from a stroke.</summary>
    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Outcome Handle( InputEvent input )
    {
        if ( input is PointerButton { Button: MouseButton.Right, Pressed: true } press && IsMenuTarget( press.Position ) && Resting is { } bounds )
        {
            return app.OpenStatusMenu( ChromeMenuNames.Hud, bounds.Translate( Shift ) );
        }

        if ( input is Tick )
        {
            app.InputHud.Tick( app.InputHudConfig );
        }

        return Outcome.Ignored;
    }

    /// <summary>
    /// The row is laid out with the surfaces before chrome dodges or avoids it, including chips that just appeared while idle. Layout runs
    /// only when the chips, output, settings or toolbar changed; ordinary pointer motion keeps the existing geometry.
    /// </summary>
    public void Reflow( )
    {
        if ( !app.InputHud.Showing )
        {
            Resting = null;

            return;
        }

        if ( Basis( ) is var basis && basis != _laidOutFor )
        {
            _laidOutFor = basis;
            Resting = Place( )?.Row;
        }
    }

    /// <summary>
    /// What the row was last laid out for: the chips, the output, the chrome revision for the HUD's options, passthrough and the language,
    /// and what it keeps clear of.
    /// </summary>
    private (int Chips, Size2 Size, long Chrome, Rect2? Toolbar, Rect2? Status, Rect2? Band) _laidOutFor;

    private (int Chips, Size2 Size, long Chrome, Rect2? Toolbar, Rect2? Status, Rect2? Band) Basis( ) =>
        (app.InputHud.Version, app.Size, app.Revisions.Chrome, app.Passthrough ? app.PassthroughLayout.Chip : app.ToolbarBounds, app.StatusLayoutBounds,
            app.StatusBandBounds);

    /// <summary>
    /// Draws the chips as last placed. They are placed again only when what they were laid out for changed or a chip is fading, whose
    /// opacity follows the frame's time; steady chips keep their nodes from frame to frame.
    /// </summary>
    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var basis = Basis( );
        if ( basis != _builtFor || app.InputHud.IsFading( app.InputHudConfig ) )
        {
            Lay( basis );
        }

        foreach ( var node in _built )
        {
            builder.Add( node );
        }
    }

    /// <summary>What the chips' nodes were made for.</summary>
    private (int Chips, Size2 Size, long Chrome, Rect2? Toolbar, Rect2? Status, Rect2? Band)? _builtFor;

    private readonly List<DisplayNode> _built = [];

    private void Lay( (int Chips, Size2 Size, long Chrome, Rect2? Toolbar, Rect2? Status, Rect2? Band) basis )
    {
        var placed = Place( );
        _builtFor = basis;
        _laidOutFor = basis;
        Resting = placed?.Row;
        _built.Clear( );
        if ( placed is not var (chips, widths, first, row) )
        {
            return;
        }

        var x = row.Left;
        for ( var index = first; index < chips.Length; index++ )
        {
            _built.Add( new( new( NodeLayer.Overlay, Name + LocalNames.Colon + index, 0 ), new( x, row.Top, x + widths[index], row.Bottom ), NodeSpace.Screen,
                chips[index] ) );

            x += widths[index] + Gap;
        }
    }

    /// <summary>The chips shown, their widths, the first of them that fits the output, and where their row is; none while no chip shows.</summary>
    private (ChipVisual[] Chips, float[] Widths, int First, Rect2 Row)? Place( )
    {
        if ( !app.InputHud.Showing )
        {
            return null;
        }

        if ( app.Size.Height < Height + Gap * 2 )
        {
            return null;
        }

        if ( _font.Size != app.InputHudConfig.FontSize )
        {
            _font = new( FontNames.Sans, app.InputHudConfig.FontSize );
        }

        var chips = app
            .InputHud.Shown( app.InputHudConfig, app.UiText.Hud )
            .ToArray( );

        if ( chips.Length == 0 )
        {
            return null;
        }

        // A long chip is cut short by the painter; the newest chips that fit the output's width show.
        var size = app.Size;
        var widths = chips
            .Select( chip => PresentationGeometry.HudChipWidth( app.TextLayout.Layout( chip.Label, _font, null, app.UiText.Language ).Size.Width ) )
            .ToArray( );

        var first = widths.Length;
        var total = -Gap;
        while ( first > 0 && total + Gap + widths[first - 1] <= size.Width - 2 * Margin )
        {
            first--;
            total += Gap + widths[first];
        }

        if ( first == widths.Length )
        {
            return null;
        }

        var position = app.InputHudConfig.Position;
        var x = position switch
        {
            InputHudPosition.BottomLeft or InputHudPosition.TopLeft => Margin,
            InputHudPosition.BottomRight or InputHudPosition.TopRight => size.Width - Margin - total,
            _ => (size.Width - total) / 2
        };

        return Top( position, size, new( x, 0, x + total, size.Height ) ) is { } top ? (chips, widths, first, new( x, top, x + total, top + Height )) : null;
    }

    /// <summary>
    /// Above the status line and the zoom pill at the bottom, or near the top; clear of the toolbar or passthrough's Draw chip where it fits.
    /// If no row fits clear of Draw, the HUD steps aside so the only exit stays visible.
    /// </summary>
    private float? Top( InputHudPosition position, Size2 size, Rect2 columns )
    {
        var atTop = position is InputHudPosition.TopCenter or InputHudPosition.TopLeft or InputHudPosition.TopRight;
        var preferred = Clamp( atTop ? 16 : size.Height - 48 - Height, size );
        Span<Rect2> obstacles = stackalloc Rect2[MaximumObstacles];
        var count = FillObstacles( obstacles );
        if ( count == 0 )
        {
            return preferred;
        }

        Span<float> candidates = stackalloc float[MaximumCandidates];
        var candidateCount = 1;
        candidates[0] = preferred;
        for ( var index = 0; index < count; index++ )
        {
            var above = obstacles[index].Top - Gap - Height;
            var below = obstacles[index].Bottom + Gap;
            candidates[candidateCount++] = atTop ? below : above;
            candidates[candidateCount++] = atTop ? above : below;
        }

        foreach ( var candidate in candidates[..candidateCount] )
        {
            var top = Clamp( candidate, size );
            var row = new Rect2( columns.Left, top, columns.Right, top + Height );
            if ( IsClear( row, obstacles[..count] ) )
            {
                return top;
            }
        }

        return null;
    }

    private const int MaximumObstacles = 3;

    private const int MaximumCandidates = 1 + 2 * MaximumObstacles;

    private int FillObstacles( Span<Rect2> obstacles )
    {
        var count = 0;
        var toolbar = app.Passthrough ? app.PassthroughLayout.Chip : app.ToolbarBounds;
        if ( toolbar is { } occupied )
        {
            obstacles[count++] = occupied;
        }

        if ( !app.Passthrough && app.StatusLayoutBounds is { } status )
        {
            obstacles[count++] = status;
        }

        if ( !app.Passthrough && app.StatusBandBounds is { } band )
        {
            obstacles[count++] = band;
        }

        return count;
    }

    private static bool IsClear( Rect2 row, ReadOnlySpan<Rect2> obstacles )
    {
        foreach ( var occupied in obstacles )
        {
            if ( row.Intersect( occupied ) is not null )
            {
                return false;
            }
        }

        return true;
    }

    private float Clamp( float top, Size2 size ) => Math.Clamp( top, Gap, MathF.Max( Gap, size.Height - Height - Gap ) );

    public long? NextDeadline( long now ) => app.InputHud.NextDeadline( app.InputHudConfig );
}

/// <summary>What the input HUD uses.</summary>
internal interface IInputHudContext : IPanelBasics, IChromeObstacles, IChromeMenus, IStateRevisions, IPassthroughChrome
{
    InputHud InputHud { get; }

    InputHudConfig InputHudConfig { get; }
}

file static class LocalNames
{
    internal const string Colon = ":";
}
