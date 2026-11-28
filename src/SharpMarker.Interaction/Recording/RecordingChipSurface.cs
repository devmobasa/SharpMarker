using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Recording;

/// <summary>Where a screen recording has got to.</summary>
public enum RecordingPhase
{
    Idle, Ready, Starting, Recording, Finishing
}

/// <summary>
/// The small mark that a recording is running, and how to end it: a click stops it. It shows in the video too, as anything on the recorded screen does, so it
/// stays small and out of the way in a corner.
/// </summary>
internal sealed class RecordingChipSurface( IRecordingChipContext app ) : ISurface
{
    internal const string Name = "recording-chip";

    private const string Key = "recording-chip:stop";

    private const float Width = 112;

    private const float Height = 30;

    private const float Margin = 12;

    private static readonly TimeSpan Repaint = TimeSpan.FromSeconds( 1 );

    /// <summary>When the time shown next changes. It is stored: a deadline worked out from now moves each time it is asked, and never comes due.</summary>
    private long _due = app.Clock.After( Repaint );

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.None;

    public int StackOrder => 30;

    public bool WantsKeys => false;

    private Rect2 Bounds => new( app.Size.Width - Width - Margin, Margin, app.Size.Width - Margin, Margin + Height );

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick tick && tick.Timestamp >= _due )
        {
            _due = app.Clock.After( tick.Timestamp, Repaint );

            return Outcome.Consumed;
        }

        if ( input is PointerButton { Pressed: false, Button: MouseButton.Left } release && Contains( release.Position ) )
        {
            return app.StopRecording( );
        }

        return input is PointerButton ? Outcome.Consumed : Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var visual = new WidgetVisual( WidgetKinds.ActionButton, app.UiText.Popup.Chrome.RecordingChip( app.RecordingElapsed ) ) { Centered = true };
        builder.Add( new( new( NodeLayer.Overlay, Key, 0 ), Bounds, NodeSpace.Screen, visual ) );
    }

    public long? NextDeadline( long now ) => _due;
}

/// <summary>
/// What a real recording is, said once before it starts: it keeps whatever was on screen, unlike a replay, whose redactions cover every frame of the file.
/// </summary>
internal sealed class RecordingStartSurface( IRecordingStartContext app ) : ISurface
{
    internal const string Name = "recording-start";

    private const string PanelKey = "recording-start:panel";

    private const string MessageKey = "recording-start:message";

    private const string StartKey = "recording-start:start";

    private const string CancelKey = "recording-start:cancel";

    private const float Width = 560;

    private const float Height = 104;

    private const float Margin = 16;

    private const float Padding = 12;

    private const float ButtonWidth = 104;

    private const float ButtonHeight = 34;

    private const float Gap = 8;

    private enum Part
    {
        None, Start, Cancel
    }

    private Part _pressed;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

    public int StackOrder => 29;

    public bool WantsKeys => true;

    private Rect2 Panel
    {
        get
        {
            var free = app.FloatingFreeArea;
            var width = MathF.Min( Width, MathF.Max( 0, free.Width - 2 * Margin ) );
            var left = free.Left + (free.Width - width) / 2;
            var top = MathF.Max( free.Top, free.Bottom - Margin - Height );

            return new( left, top, left + width, top + Height );
        }
    }

    private Rect2 CancelButton
    {
        get
        {
            var panel = Panel;

            return new( panel.Right - Padding - ButtonWidth, panel.Bottom - Padding - ButtonHeight, panel.Right - Padding, panel.Bottom - Padding );
        }
    }

    private Rect2 StartButton => new( CancelButton.Left - Gap - ButtonWidth, CancelButton.Top, CancelButton.Left - Gap, CancelButton.Bottom );

    public bool Contains( Point2 point ) => Panel.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

    public Outcome Handle( InputEvent input ) => input switch
    {
        KeyEvent { Pressed: true, Key: KeyCode.Escape } => app.CancelRecording( ),
        KeyEvent { Pressed: true, Key: KeyCode.Enter } => app.StartRecording( ),
        KeyEvent => Outcome.Consumed,
        PointerButton { Button: MouseButton.Left } button => Button( button ),
        _ => Outcome.Ignored
    };

    private Outcome Button( PointerButton button )
    {
        var part = PartAt( button.Position );
        if ( button.Pressed )
        {
            _pressed = part;

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = Part.None;
        if ( part != pressed )
        {
            return Outcome.Consumed;
        }

        return part switch
        {
            Part.Start => app.StartRecording( ),
            Part.Cancel => app.CancelRecording( ),
            _ => Outcome.Consumed
        };
    }

    private Part PartAt( Point2 point )
    {
        if ( StartButton.Contains( point ) )
        {
            return Part.Start;
        }

        return CancelButton.Contains( point ) ? Part.Cancel : Part.None;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var text = app.UiText.Popup.Chrome;
        var panel = Panel;
        var message = new Rect2( panel.Left + Padding, panel.Top + Padding, panel.Right - Padding, CancelButton.Top - Gap );
        Add( builder, PanelKey, panel, new WidgetVisual( WidgetKinds.Panel, "" ) );
        Add( builder, MessageKey, message, new WidgetVisual( WidgetKinds.Label, text.RecordingWarning ) );
        Add( builder, StartKey, StartButton, Action( text.RecordingStart, Part.Start ) );
        Add( builder, CancelKey, CancelButton, Action( text.RecordingCancel, Part.Cancel ) );
    }

    private WidgetVisual Action( string label, Part part ) => new( WidgetKinds.ActionButton, label, Pressed: _pressed == part ) { Centered = true };

    private static void Add( DisplayListBuilder builder, string key, Rect2 bounds, object visual ) =>
        builder.Add( new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, visual ) );

    public long? NextDeadline( long now ) => null;
}
