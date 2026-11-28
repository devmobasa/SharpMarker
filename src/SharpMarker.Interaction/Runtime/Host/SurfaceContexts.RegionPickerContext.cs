using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class RegionPickerContext : IRegionPickerContext, IMeasureContext, ITextScanContext
{
    public UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    /// <summary>The listed windows on screen for the listing and view they were placed for, so frames between changes reuse them.</summary>
    private (ImmutableArray<PickerWindow> Windows, Viewport? View, ImmutableArray<Rect2> Screen) _screens;

    internal RegionPickerContext( InteractionRuntime owner ) => _owner = owner;

    public Size2 Size => _owner.State.Viewport.Size;

    public float Zoom => _owner.State.Viewport.Zoom;

    public Rect2 Coordinates( Rect2 screen ) => _owner.RegionPicking.Coordinates( screen );

    public InteractionClock Clock => _owner.State.Clock;

    /// <summary>The text scan stays still and its result shows at once, as <c>ui.reducedMotion</c> asks.</summary>
    public bool MotionReduced => _owner.State.Config.Ui.MotionReduced;

    /// <summary>The frozen desktop that a pick reads has arrived.</summary>
    public bool Ready => _owner.State.Viewport.Frozen is not null;

    /// <summary>The picker's switches, read as each frame is built, so a configuration reload applies to an open picker.</summary>
    public CaptureConfig Settings => _owner.State.Config.Capture;

    public string Legend => _owner.RegionPicking.Purpose switch
    {
        TextPurpose => UiText.Capture.TextLegend,
        ImageObjectPurpose => UiText.Capture.ImageLegend,
        _ => UiText.Capture.RegionLegend
    };

    /// <summary>The legend while windows are listed, which adds that Space chooses among them.</summary>
    public string WindowsLegend => _owner.RegionPicking.Purpose switch
    {
        TextPurpose => UiText.Capture.TextWindowsLegend,
        ImageObjectPurpose => UiText.Capture.ImageWindowsLegend,
        _ => UiText.Capture.RegionWindowsLegend
    };

    public bool Bound( KeyEvent key ) => _owner.RegionPicking.Purpose is { } purpose &&
                                           _owner
                                               .Commands.Matches( key )
                                               .Any( match => match.Name == purpose.Command );

    public bool IsPickerCommand( string name ) => _owner.RegionPicking.Purpose?.Command == name;

    /// <summary>The key of the measure command, which closes the ruler as it opened it.</summary>
    public bool MeasureBound( KeyEvent key ) => _owner
        .Commands.Matches( key )
        .Any( match => match.Name == RegionPicking.MeasureCommand );

    public Outcome EndMeasure( ) => _owner.RegionPicking.EndMeasure( );

    /// <summary>The topmost listed window under a screen point: its bounds on screen and its whole logical size, when the compositor told it.</summary>
    public (Rect2 Screen, Size2? LogicalSize)? WindowAt( Point2 screen ) =>
        WindowIndexAt( screen ) is { } index ? (Windows[index], _owner.RegionPicking.Windows[index].LogicalSize) : null;

    /// <summary>Where the topmost listed window under a screen point is in <see cref="Windows"/>; null where no window is.</summary>
    public int? WindowIndexAt( Point2 screen )
    {
        var desktop = _owner.State.Viewport.ToDesktop( screen );
        var windows = _owner.RegionPicking.Windows;
        for ( var index = 0; index < windows.Length; index++ )
        {
            if ( windows[index].Bounds.Contains( desktop ) )
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>Every listed window's bounds on screen, topmost first; empty until the compositor has told them.</summary>
    public ImmutableArray<Rect2> Windows
    {
        get
        {
            var windows = _owner.RegionPicking.Windows;
            var viewport = _owner.State.Viewport;
            if ( _screens.Windows != windows || _screens.View != viewport )
            {
                _screens = (windows, viewport, PlaceOnScreen( windows, viewport ));
            }

            return _screens.Screen;
        }
    }

    private static ImmutableArray<Rect2> PlaceOnScreen( ImmutableArray<PickerWindow> windows, Viewport viewport )
    {
        var screen = ImmutableArray.CreateBuilder<Rect2>( windows.Length );
        foreach ( var window in windows )
        {
            screen.Add( viewport.DesktopToScreen( window.Bounds ) );
        }

        return screen.MoveToImmutable( );
    }

    /// <summary>Where the pointer is now, so a surface opened by a key starts where the pointer already is.</summary>
    public Point2 Pointer => _owner.Held.Pointer;

    public Outcome Choose( Rect2 screen ) => _owner.RegionPicking.Choose( screen );

    public Outcome Cancel( ) => _owner.RegionPicking.End( "" );

    /// <summary>The picker left the stack; its session ends, and what that tells the App waits for the change that removed it.</summary>
    public void Left( ) => _owner.RegionPicking.Left( );
}
