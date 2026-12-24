using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Capture;

/// <summary>
/// A scrim over the screen with a hole around <paramref name="Region"/>: corner marks around a dragged region, an accent outline around
/// the <paramref name="Window"/> a click would pick. A chip in <paramref name="SizeBounds"/>, by the pointer, gives its <paramref name="Size"/>,
/// and a one-line legend explains the picker. While windows are chosen by key, every listed window is framed faintly: the
/// <paramref name="Candidates"/>.
/// </summary>
public sealed record ScreenRegionVisual( Rect2? Region, string? Legend, bool Window = false, string? Size = null, Rect2? SizeBounds = null,
    ImmutableArray<Rect2> Candidates = default );

/// <summary>What a picked region is for, and the command whose key cancels the picker again.</summary>
internal abstract record RegionPurpose( string Command );

/// <summary>Copy text from screen.</summary>
internal sealed record TextPurpose( ) : RegionPurpose( CommandNames.CopyTextFromScreen );

/// <summary>A screenshot of the region, delivered to <paramref name="Sink"/>.</summary>
internal sealed record ScreenshotPurpose( string Name, string Sink, bool Review = false, bool IncludeDrawings = false ) : RegionPurpose( Name );

internal sealed record QuestionPurpose( ScreenQuestion Question ) : RegionPurpose( QuestionNames.Surface );

/// <summary>Capture region as image object.</summary>
internal sealed record ImageObjectPurpose( ) : RegionPurpose( CommandNames.CaptureRegionObject );

/// <summary>
/// The region picker over the frozen desktop, as in wayscriber. A drag picks a region; without one, the window under the pointer is
/// outlined and a click picks it. Space switches to choosing windows, by pointer or by Super+arrows and Enter, and back. Ctrl+A picks the
/// whole screen, and Escape, a right click or the command's key again cancels. Until the freeze arrives the picker only waits.
/// </summary>
internal sealed partial class RegionPickerSurface( IRegionPickerContext app, Point2 pointer, QuestionTarget target = QuestionTarget.Screen )
    : ILocalizedCommandRefusal
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.RegionPicker );

    /// <summary>A drag smaller than this on either side is taken for a click, which picks the window under it, if any.</summary>
    internal const float MinimumSide = 4;

    private Point2? _anchor;

    private Point2 _pointer = pointer;

    /// <summary>The first drag hides the legend for the rest of the picker, as wayscriber's does.</summary>
    private bool _legendDismissed;

    /// <summary>The chip's last text and the numbers it shows, so frames while they hold allocate no new text.</summary>
    private (float First, float Second, bool Position, string? Text) _readout;

    private bool WindowOnly => target == QuestionTarget.Window;

    private bool AllowsWindowToggle => target == QuestionTarget.Screen;

    public SurfaceId Id => SurfaceId;

    /// <summary>However the picker leaves, by its own exits, a hide, a scene change or a move to another monitor, it ends the same way.</summary>
    public void Closed( ) => app.Left( );

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys;

    public int StackOrder => 60;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Capture.CloseTheRegionPickerFirst;

    public Outcome? HandleCommand( string name ) => app.IsPickerCommand( name ) ? app.Cancel( ) : null;

    public bool Contains( Point2 point ) => true;

    public string Cursor( Point2 point ) => "crosshair";

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input ) => input switch
    {
        KeyEvent { Pressed: true } key => Key( key ),
        PointerButton { Button: MouseButton.Right, Pressed: true } => app.Cancel( ),
        PointerButton { Button: MouseButton.Left } button when ChoosingWindows => WindowButton( button ),
        PointerButton { Button: MouseButton.Left } button => Button( button ),
        PointerMoved moved => Move( moved.Position ),
        InteractionCanceled or FocusChanged { Gained: false } => Drop( ),
        _ => Outcome.Consumed
    };

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape || app.Bound( key ) )
        {
            return app.Cancel( );
        }

        if ( target != QuestionTarget.Window && key.Key == KeyCode.A && key.Mods.HasFlag( Modifiers.Ctrl ) && app.Ready )
        {
            return app.Choose( new( 0, 0, app.Size.Width, app.Size.Height ) );
        }

        return WindowKey( key );
    }

    private Outcome Button( PointerButton button )
    {
        _pointer = button.Position;
        if ( button.Pressed )
        {
            _anchor = app.Ready ? button.Position : null;
            _legendDismissed |= app.Ready;

            return Outcome.Consumed;
        }

        if ( _anchor is not { } anchor )
        {
            return Outcome.Consumed;
        }

        _anchor = null;
        var region = Rect2.FromPoints( anchor, button.Position );
        if ( region is { Width: >= MinimumSide, Height: >= MinimumSide } )
        {
            return app.Choose( region );
        }

        return target != QuestionTarget.Region && app.WindowAt( button.Position ) is { } window ? app.Choose( window.Screen ) : Outcome.Consumed;
    }

    private Outcome Move( Point2 point )
    {
        _pointer = point;
        if ( ChoosingWindows )
        {
            _chosen = app.WindowIndexAt( point );
        }

        return Outcome.Consumed;
    }

    private Outcome Drop( )
    {
        _anchor = null;
        _windowPress = false;

        return Outcome.Consumed;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var full = new Rect2( 0, 0, layout.Viewport.Width, layout.Viewport.Height );
        var (visual, loupe) = ChoosingWindows ? (WindowsVisual( layout.Viewport ), null) : AreaVisual( layout.Viewport );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.RegionPicker, 0 ), full, NodeSpace.Screen, visual ) );
        LoupeVisual.Add( builder, LocalNames.Loupe, _pointer, loupe );
    }

    /// <summary>
    /// A region being dragged, else the window under the pointer, with the legend until the first drag; while a region is dragged, the loupe
    /// if it is switched on and the chip leaves room for it.
    /// </summary>
    private (ScreenRegionVisual Visual, Rect2? Loupe) AreaVisual( Size2 viewport )
    {
        var selection = _anchor is { } anchor ? Rect2.FromPoints( anchor, _pointer ) : ( Rect2? ) null;
        var window = selection is null && app.Ready && target != QuestionTarget.Region
            ? app.WindowAt( _pointer )
                ?.Screen
            : null;

        var shown = selection ?? window;
        var readout = app.Ready ? Readout( shown ) : null;
        var loupe = selection is not null && app.Settings.ShowRegionLoupe ? LoupeVisual.Panel( _pointer, viewport ) : null;
        var (chip, shownLoupe) = PlaceReadout( readout, loupe, viewport );

        return (new( shown, AreaLegend( ), selection is null && window is not null, readout, chip ), shownLoupe);
    }

    /// <summary>
    /// The readout's chip by the pointer, clear of the loupe. Where no place keeps the chip whole beside the loupe, as on a short or narrow
    /// output, the loupe gives way to the readout. The chip never covers the pointer; where nothing else keeps it off, it is left out.
    /// </summary>
    private (Rect2? Chip, Rect2? Loupe) PlaceReadout( string? readout, Rect2? loupe, Size2 viewport )
    {
        if ( readout is null )
        {
            return (null, loupe);
        }

        if ( SizeChipLayout.Place( _pointer, viewport, loupe ) is { } chip )
        {
            return (chip, loupe);
        }

        return (SizeChipLayout.Place( _pointer, viewport, null ), null);
    }

    /// <summary>Until the freeze arrives the legend says so; then it gives the keys, naming Space once windows are listed.</summary>
    private string? AreaLegend( )
    {
        if ( !app.Ready )
        {
            return app.UiText.Capture.FreezingTheScreen;
        }

        if ( target == QuestionTarget.Region )
        {
            return Legend( app.UiText.Capture.QuestionRegionLegend );
        }

        return Legend( app.Windows.IsEmpty ? app.Legend : app.WindowsLegend );
    }

    /// <summary>The key legend, unless the settings hide it or a drag has dismissed it.</summary>
    private string? Legend( string legend ) => app.Settings.ShowRegionLegend && !_legendDismissed ? legend : null;

    /// <summary>
    /// What the chip by the pointer reads, unless the settings hide it: the size of the region or window that would be picked, or before one
    /// the pointer's position, both in the coordinates the region is cropped in.
    /// </summary>
    private string? Readout( Rect2? shown )
    {
        if ( !app.Settings.ShowRegionSizeReadout )
        {
            return null;
        }

        if ( shown is { } picked )
        {
            var region = app.Coordinates( picked );

            return ReadoutText( MathF.Round( region.Width ), MathF.Round( region.Height ), position: false );
        }

        var point = app.Coordinates( new( _pointer.X, _pointer.Y, _pointer.X, _pointer.Y ) );

        return ReadoutText( MathF.Max( 0, MathF.Floor( point.Left ) ), MathF.Max( 0, MathF.Floor( point.Top ) ), position: true );
    }

    private string ReadoutText( float first, float second, bool position )
    {
        if ( _readout.Text is { } text && (_readout.First, _readout.Second, _readout.Position) == (first, second, position) )
        {
            return text;
        }

        var formatted = position ? $"{first}, {second}" : $"{first} × {second}";
        _readout = (first, second, position, formatted);

        return formatted;
    }

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const string RegionPicker = "region-picker";

    internal const string Loupe = "region-picker:loupe";
}
