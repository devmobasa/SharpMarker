using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Replay;

/// <summary>The timeline: where the range, the place shown and the marks fall, each from 0 to 1 along it.</summary>
/// <summary>The picture fading to a colour as a replay changes page; <paramref name="Amount"/> runs from 0 to 1.</summary>
public sealed record ReplayFadeVisual( Rgba Color, float Amount );

public sealed record ReplayTimelineVisual( float First, float Last, float Position )
{
    /// <summary>The sections cut out, from 0 to 1 along the timeline.</summary>
    public ImmutableArray<(float From, float To)> Cuts { get; init; } = [];

    /// <summary>Where a cut in progress starts.</summary>
    public float? CutStart { get; init; }

    /// <summary>Where each new page starts along a board's timeline.</summary>
    public ImmutableArray<float> PageStarts { get; init; } = [];

    public float? MarkStart { get; init; }

    public float? MarkEnd { get; init; }
}

/// <summary>
/// The replay player's bar. Dragging on the timeline shows the page as it was, its two handles choose the range, and the bar saves that range. It shows
/// only while a replay is open, and takes the keys: Space plays or pauses, the arrows step, Home and End go to the range's ends, [ and ] set them here,
/// C cuts a section out, Ctrl+S saves, Enter and Ctrl+C save and copy, and ? lists them.
/// </summary>
internal sealed partial class ReplayBarSurface( IReplayBarContext app, ReplayPlayer player ) : ISurface
{
    internal const string Name = "replay-bar";

    /// <summary>How near a handle a press takes the handle rather than moving the place shown, in logical pixels.</summary>
    private const float HandleReach = 10;

    private const string StartKey = "[";

    private const string EndKey = "]";

    private const string KeysKey = "?";

    private static readonly Rgba Black = new( 0, 0, 0 );

    private static readonly Rgba White = new( 255, 255, 255 );

    private enum Drag
    {
        None, Place, First, Last
    }

    private Drag _drag;

    private ReplayPart _pressed;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

    /// <summary>Below a menu the bar opens, above the rest of the chrome.</summary>
    public int StackOrder => 29;

    public bool WantsKeys => true;

    private ReplayBarLayout Layout => ReplayBarLayout.For( app.FloatingFreeArea );

    public bool Contains( Point2 point ) => Layout.Panel.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button )
    {
        if ( !Contains( point ) )
        {
            return Claim.None;
        }

        return button == MouseButton.Left ? Claim.Capture : Claim.Consume;
    }

    public Outcome Handle( InputEvent input ) => input switch
    {
        KeyEvent { Pressed: true } key => Key( key ),
        KeyEvent => Outcome.Consumed,
        PointerButton { Button: MouseButton.Left } button => Button( button ),
        PointerMoved motion when _drag != Drag.None => Dragged( motion.Position ),
        PointerMoved motion => Hovered( motion.Position ),
        PointerLeft => Left( ),
        Tick tick => Ticked( tick.Timestamp ),
        InteractionCanceled => Released( ),
        _ => Outcome.Ignored
    };

    /// <summary>
    /// The replay shows only with its bar: whatever takes the bar away, as a page change's sweep before a change that is then refused, ends
    /// the replay with it. Closing the replay takes the bar away first, so this finds nothing left to stop.
    /// </summary>
    public void Closed( ) => app.StopReplay( );

    private Outcome Key( KeyEvent key )
    {
        switch ( key.Key )
        {
            case KeyCode.Escape:
                return Escaped( );
            case KeyCode.Space:
                app.PlayOrPauseReplay( );

                return Outcome.Consumed;
            case KeyCode.Enter:
                return Save( copy: true );
            default:
                return PlaceKey( key );
        }
    }

    /// <summary>Escape lets go of a cut in progress first, as closing would lose the range and the cuts with it.</summary>
    private Outcome Escaped( )
    {
        if ( player.CutStart is null )
        {
            return app.StopReplay( );
        }

        app.CancelReplayCut( );

        return Outcome.Consumed;
    }

    private Outcome PlaceKey( KeyEvent key )
    {
        var place = key.Key switch
        {
            KeyCode.ArrowLeft => player.Position - 1,
            KeyCode.ArrowRight => player.Position + 1,
            KeyCode.Home => player.First,
            KeyCode.End => player.Last,
            _ => ( int? ) null
        };

        if ( place is { } index )
        {
            app.ShowReplayPlace( index );

            return Outcome.Consumed;
        }

        return EndKeys( key );
    }

    private Outcome EndKeys( KeyEvent key )
    {
        if ( key is { Key: KeyCode.C or KeyCode.S, Mods: Modifiers.Ctrl } )
        {
            return Save( copy: key.Key == KeyCode.C );
        }

        if ( key.Key == KeyCode.C && key.Mods == Modifiers.None )
        {
            app.CutReplay( );

            return Outcome.Consumed;
        }

        if ( key.Text == KeysKey )
        {
            return app.OpenStatusMenu( ChromeMenuNames.ReplayKeys, MenuAnchor( Layout.Keys ) );
        }

        if ( key.Text == StartKey )
        {
            app.MoveReplayStart( player.Position );
        }
        else if ( key.Text == EndKey )
        {
            app.MoveReplayEnd( player.Position );
        }

        return Outcome.Consumed;
    }

    private Outcome Button( PointerButton button )
    {
        if ( button.Pressed )
        {
            return Pressed( button.Position );
        }

        var drag = _drag;
        var pressed = _pressed;
        Released( );
        if ( drag != Drag.None || pressed == ReplayPart.None || Layout.PartAt( button.Position ) != pressed )
        {
            return Outcome.Consumed;
        }

        return Clicked( pressed );
    }

    private Outcome Pressed( Point2 point )
    {
        _tooltip?.Click( );
        _pressed = Layout.PartAt( point );
        if ( _pressed != ReplayPart.Timeline )
        {
            return Outcome.Consumed;
        }

        _drag = DragAt( point.X );

        return Dragged( point );
    }

    private Drag DragAt( float x )
    {
        if ( MathF.Abs( x - X( player.First ) ) <= HandleReach )
        {
            return Drag.First;
        }

        return MathF.Abs( x - X( player.Last ) ) <= HandleReach ? Drag.Last : Drag.Place;
    }

    private Outcome Dragged( Point2 point )
    {
        var index = Index( point.X );
        switch ( _drag )
        {
            case Drag.First:
                app.MoveReplayStart( index );

                break;
            case Drag.Last:
                app.MoveReplayEnd( index );

                break;
            default:
                app.ShowReplayPlace( index );

                break;
        }

        return Outcome.Consumed;
    }

    private Outcome Released( )
    {
        _drag = Drag.None;
        _pressed = ReplayPart.None;

        return Outcome.Consumed;
    }

    private Outcome Clicked( ReplayPart part )
    {
        switch ( part )
        {
            case ReplayPart.Play:
                app.PlayOrPauseReplay( );

                return Outcome.Consumed;
            case ReplayPart.Scope:
                return app.OpenStatusMenu( ChromeMenuNames.ReplayScope, MenuAnchor( Layout.Scope ) );
            case ReplayPart.Range:
                return app.OpenStatusMenu( ChromeMenuNames.ReplayRange, MenuAnchor( Layout.Range ) );
            case ReplayPart.Speed:
                return app.OpenStatusMenu( ChromeMenuNames.ReplaySpeed, MenuAnchor( Layout.Speed ) );
            case ReplayPart.More:
                return app.OpenStatusMenu( ChromeMenuNames.ReplayMore, MenuAnchor( Layout.More ) );
            case ReplayPart.Keys:
                return app.OpenStatusMenu( ChromeMenuNames.ReplayKeys, MenuAnchor( Layout.Keys ) );
            case ReplayPart.Cut:
                app.CutReplay( );

                return Outcome.Consumed;
            case ReplayPart.Format:
                return app.OpenStatusMenu( ChromeMenuNames.ReplayFormat, MenuAnchor( Layout.Format ) );
            case ReplayPart.Copy:
                return Save( copy: true );
            case ReplayPart.Save:
                return Save( copy: false );
            case ReplayPart.Close:
                return app.StopReplay( );
            default:
                return Outcome.Consumed;
        }
    }

    /// <summary>The whole height of the bar under a part, so the part's menu opens above the bar rather than over the timeline.</summary>
    private Rect2 MenuAnchor( Rect2 part ) => new( part.Left, Layout.Panel.Top, part.Right, Layout.Panel.Bottom );

    /// <summary>Saves the range in the format chosen; a copy also puts the saved file on the clipboard.</summary>
    private Outcome Save( bool copy )
    {
        player.CopyOnSave = copy;
        var outcome = app.Execute( player.Format == ReplayFormat.Gif ? CommandNames.ExportReplayGif : CommandNames.ExportReplayMp4 );
        player.CopyOnSave = false;

        return outcome;
    }

    private float Fraction( int index ) => player.Frames.Length < 2 ? 0 : index / ( float ) (player.Frames.Length - 1);

    private float X( int index ) => Layout.Timeline.Left + Fraction( index ) * Layout.Timeline.Width;

    private int Index( float x )
    {
        var along = Math.Clamp( (x - Layout.Timeline.Left) / Layout.Timeline.Width, 0, 1 );

        return ( int ) MathF.Round( along * (player.Frames.Length - 1) );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var bar = Layout;
        var text = app.UiText.Popup.Chrome;
        var range = text.ReplayRangeName( player.Range, player.Settings.LastSteps, player.Settings.LastMinutes );
        var format = player.Format == ReplayFormat.Gif ? LocalNames.Gif : LocalNames.Mp4;
        var icon = player.Playing ? ProtocolNames.ReplayPause : ProtocolNames.ReplayPlay;
        var timeline = new ReplayTimelineVisual( Fraction( player.First ), Fraction( player.Last ), Fraction( player.Position ) )
        {
            MarkStart = Mark( player.Timeline.MarkStart ),
            MarkEnd = Mark( player.Timeline.MarkEnd ),
            PageStarts = player.PageStartPlaces,
            Cuts = [.. player.Cuts.Select( cut => (Fraction( cut.First ), Fraction( cut.Last )) )],
            CutStart = Mark( player.CutStart )
        };

        var readout = text.ReplayReadout( player.Steps, player.Frames.Length - 1, Seconds( ) );
        AddFade( builder );
        Add( builder, LocalNames.Panel, bar.Panel, new WidgetVisual( WidgetKinds.Panel, "" ) );
        Add( builder, LocalNames.Play, bar.Play, Action( "", ReplayPart.Play ) with { IconKey = icon } );
        Add( builder, LocalNames.Timeline, bar.Timeline, timeline );
        Add( builder, LocalNames.Readout, bar.Readout, new WidgetVisual( WidgetKinds.Label, readout ) );
        Add( builder, LocalNames.Scope, bar.Scope, Action( text.ReplayScopeName( player.Scope ), ReplayPart.Scope ) with { Opens = true } );
        Add( builder, LocalNames.Range, bar.Range, Action( range, ReplayPart.Range ) with { Opens = true } );
        Add( builder, LocalNames.Speed, bar.Speed, Action( text.ReplaySpeedName( player.Speed ), ReplayPart.Speed ) with { Opens = true } );
        Add( builder, LocalNames.More, bar.More, Action( LocalNames.Ellipsis, ReplayPart.More ) );
        if ( !bar.Keys.IsEmpty )
        {
            Add( builder, LocalNames.Keys, bar.Keys, Action( KeysKey, ReplayPart.Keys ) );
        }

        if ( !bar.Cut.IsEmpty )
        {
            Add( builder, LocalNames.Cut, bar.Cut, Action( CutLabel( ), ReplayPart.Cut ) );
        }

        if ( !bar.Copy.IsEmpty )
        {
            Add( builder, LocalNames.Copy, bar.Copy, Action( "", ReplayPart.Copy ) with { IconKey = ProtocolNames.PickerCopy } );
        }

        Add( builder, LocalNames.Save, bar.Save, Action( text.ReplaySave, ReplayPart.Save ) with { Positive = true } );
        Add( builder, LocalNames.Format, bar.Format, Action( format, ReplayPart.Format ) with { Opens = true } );
        Add( builder, LocalNames.Close, bar.Close, Action( "×", ReplayPart.Close ) );
        AddTooltip( builder );
    }

    /// <summary>What the Cut button will do at the place shown.</summary>
    private string CutLabel( )
    {
        var text = app.UiText.Popup.Chrome;
        if ( ReplayCuts.At( player.Cuts, player.Position ) is not null )
        {
            return text.ReplayCutRestore;
        }

        return player.CutStart is null ? text.ReplayCut : text.ReplayCutEnd;
    }

    /// <summary>The fade lies over the drawing and under the chrome, which stays to work.</summary>
    private void AddFade( DisplayListBuilder builder )
    {
        var amount = player.Fade( );
        if ( amount > 0 )
        {
            var shade = player.Settings.Transition == ReplayPageTransition.FadeBlack ? Black : White;
            var screen = new Rect2( 0, 0, app.Size.Width, app.Size.Height );
            builder.Add( new( new( NodeLayer.Presentation, LocalNames.Fade, 0 ), screen, NodeSpace.Screen, new ReplayFadeVisual( shade, amount ) ) );
        }
    }

    private int Seconds( ) => ( int ) Math.Ceiling( player.Seconds );

    private float? Mark( int? index ) => index is { } frame ? Fraction( frame ) : null;

    private WidgetVisual Action( string label, ReplayPart part ) => new( WidgetKinds.ActionButton, label, Pressed: _pressed == part ) { Centered = true };

    private static void Add( DisplayListBuilder builder, string key, Rect2 bounds, object visual ) =>
        builder.Add( new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, visual ) );

}

file static class LocalNames
{
    internal const string Panel = "replay-bar:panel";

    internal const string Play = "replay-bar:play";

    internal const string Timeline = "replay-bar:timeline";

    internal const string Readout = "replay-bar:readout";

    internal const string Scope = "replay-bar:scope";

    internal const string Range = "replay-bar:range";

    internal const string Speed = "replay-bar:speed";

    internal const string More = "replay-bar:more";

    internal const string Keys = "replay-bar:keys";

    internal const string Cut = "replay-bar:cut";

    internal const string Fade = "replay-bar:fade";

    internal const string Ellipsis = "…";

    internal const string Copy = "replay-bar:copy";

    internal const string Save = "replay-bar:save";

    internal const string Format = "replay-bar:format";

    internal const string Close = "replay-bar:close";

    internal const string Gif = "GIF";

    internal const string Mp4 = "MP4";
}
