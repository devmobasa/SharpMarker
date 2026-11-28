using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private Modifiers _dragModifiers;

    private bool _hasDragPointer;

    /// <summary>The hint as the last settle found it, which the toolbar highlights; a change of it alone still asks for a frame.</summary>
    internal (Tool Tool, Rgba? Color)? DragToolHint { get; private set; }

    /// <summary>Notes the hint as the settle finds it. The badge follows the pointer, so an input that changes it or settles while it shows repaints.</summary>
    private Outcome RefreshDragToolHint( Outcome result )
    {
        var changed = UpdateDragToolHint( ) || DragToolHint is not null;
        if ( changed && !result.RequestsFrame )
        {
            return result.Combine( Outcome.Consumed );
        }

        return result;
    }

    private bool UpdateDragToolHint( )
    {
        var next = ResolveDragToolHint( );
        var changed = DragToolHint != next;
        DragToolHint = next;

        return changed;
    }

    private (Tool Tool, Rgba? Color)? ResolveDragToolHint( )
    {
        if ( !State.Config.Drawing.DragToolHints || !CanOfferDragToolHint( _dragModifiers ) )
        {
            return null;
        }

        return Canvas.DragHint( _dragModifiers );
    }

    internal bool CanOfferDragToolHint( Modifiers mods )
    {
        if ( !_hasDragPointer || (mods & (Modifiers.Ctrl | Modifiers.Shift)) == Modifiers.None && !Held.Tab ||
             Held.PointerAway || Router.ButtonsHeld || Text.Active is not null || Router.AcceptsText ||
             State.ChromeMode == ChromeMode.Passthrough || State.PresenterToolLocked )
        {
            return false;
        }

        var surfaces = State.Surfaces.Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            if ( (surfaces[index].Traits & (SurfaceTraits.Modal | SurfaceTraits.HidePresentation)) != 0 )
            {
                return false;
            }

            if ( surfaces[index] is IDodging { Resting: { } bounds } && bounds.Translate( surfaces[index].Shift ).Contains( Held.Pointer ) )
            {
                return false;
            }
        }

        return Router.SurfaceAt( Held.Pointer )?.Value == SurfaceNames.Canvas;
    }

    private void TrackDragModifiers( InputEvent input )
    {
        if ( input is PointerMoved or PointerButton )
        {
            _hasDragPointer = true;
        }

        _dragModifiers = input switch
        {
            KeyEvent key => key.Mods,
            PointerMoved motion => motion.Mods,
            PointerButton button => button.Mods,
            FocusChanged { Gained: false } or PointerCanceled => Modifiers.None,
            _ => input is KeyHoldCanceled canceled ? DragToolModifiers.AfterCancellation( Held, canceled.Key, _dragModifiers ) : _dragModifiers
        };
    }

    /// <summary>
    /// Presentation nodes never enter captures, exports or sampled pixels. There is no animation or frame deadline. The badge reads the hint as
    /// things are now, so a frame never shows one that no longer applies, however the change came about.
    /// </summary>
    private void BuildDragToolHint( DisplayListBuilder builder )
    {
        if ( ResolveDragToolHint( ) is not { } hint )
        {
            return;
        }

        var size = State.Viewport.Size;
        var left = Math.Clamp( Held.Pointer.X + LocalNames.PointerGap, 0, MathF.Max( 0, size.Width - LocalNames.BadgeSize ) );
        var top = Math.Clamp( Held.Pointer.Y + LocalNames.PointerGap, 0, MathF.Max( 0, size.Height - LocalNames.BadgeSize ) );
        var bounds = new Rect2( left, top, left + LocalNames.BadgeSize, top + LocalNames.BadgeSize );
        var icon = DragHintIcons[hint.Tool];
        if ( _badge is not { Payload: WidgetVisual kept } || _badge.Bounds != bounds || kept.IconKey != icon || kept.Color != hint.Color )
        {
            var visual = new WidgetVisual( WidgetKinds.Button, "" )
            {
                Look = WidgetLook.PresetSlot,
                Hovered = true,
                IconKey = icon,
                Color = hint.Color
            };

            _badge = new( new( NodeLayer.Presentation, LocalNames.DragBadge, 0 ), bounds, NodeSpace.Screen, visual );
        }

        builder.Add( _badge );
    }

    /// <summary>The badge as last drawn, kept while it stays where it is and shows the same tool and colour.</summary>
    private DisplayNode? _badge;

    /// <summary>Each drag tool's icon: the id of the first command that chooses it, as the catalogue orders them.</summary>
    private static readonly IReadOnlyDictionary<Tool, string> DragHintIcons = CreateDragHintIcons( );

    private static Dictionary<Tool, string> CreateDragHintIcons( )
    {
        var icons = new Dictionary<Tool, string>( );
        foreach ( var command in CommandSpecifications.All )
        {
            if ( DragShortcutBindings.ToolFor( command.Id ) is { } tool )
            {
                icons.TryAdd( CanvasSurface.ToTool( tool ), command.Id.Value );
            }
        }

        return icons;
    }
}

file static class DragToolModifiers
{
    internal static Modifiers AfterCancellation( HeldInput held, KeyCode key, Modifiers previous )
    {
        var (modifier, otherKey) = ( uint ) key switch
        {
            InputHudKeyCodes.ControlLeft => (Modifiers.Ctrl, InputHudKeyCodes.ControlRight),
            InputHudKeyCodes.ControlRight => (Modifiers.Ctrl, InputHudKeyCodes.ControlLeft),
            InputHudKeyCodes.ShiftLeft => (Modifiers.Shift, InputHudKeyCodes.ShiftRight),
            InputHudKeyCodes.ShiftRight => (Modifiers.Shift, InputHudKeyCodes.ShiftLeft),
            InputHudKeyCodes.AltLeft => (Modifiers.Alt, InputHudKeyCodes.AltRight),
            InputHudKeyCodes.AltRight => (Modifiers.Alt, InputHudKeyCodes.AltLeft),
            InputHudKeyCodes.SuperLeft => (Modifiers.Super, InputHudKeyCodes.SuperRight),
            InputHudKeyCodes.SuperRight => (Modifiers.Super, InputHudKeyCodes.SuperLeft),
            _ => (Modifiers.None, ( uint ) KeyCode.None)
        };

        return modifier != Modifiers.None && !held.KeyHeld( ( KeyCode ) otherKey ) ? previous & ~modifier : previous;
    }
}

file static class LocalNames
{
    internal const string DragBadge = "drag-tool:badge";

    internal const float BadgeSize = 32;

    internal const float PointerGap = 18;
}
