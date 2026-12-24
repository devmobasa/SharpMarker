using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// Over the palette, Ctrl+Enter (or Ctrl+E) asks for a command's new shortcut: the next key pressed with its modifiers becomes it. A command with two keys
/// or more shows them first as chips, with Add after them: the arrows choose one, Enter or a click records a key in its place or beside
/// them, and Delete takes the chosen key away, so changing one key never loses the others. A modifier alone waits for the key; Escape
/// goes back to the chips, or cancels, and a click outside cancels. A key another command has, or one that cannot be a shortcut, is
/// refused with the reason, and the panel stays for another try. It takes no text, so an input method never sees the key.
/// </summary>
internal sealed partial class ShortcutCaptureSurface( IShortcutCaptureContext app, CommandDef command ) : ILocalizedCommandRefusal
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.ShortcutCapture );

    private const float Width = 440, Line = 26, Padding = 12, ChipGap = 8, ChipPadding = 24;

    private static readonly TextStyle ChipFont = new( FontNames.Sans, 13 );

    /// <summary>Whether the card takes a key or shows the chips, and for which chip; <see cref="Change"/> is its only writer.</summary>
    private CaptureMode _mode = CaptureMode.For( KeysOf( app.ShortcutChords( command ) ) );

    private string? _refusal;

    private int _choice;

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys | SurfaceTraits.Modal | SurfaceTraits.DismissOnOutsidePress |
                                   SurfaceTraits.ClosesOnLanguageChange | SurfaceTraits.ServesDrawing;

    public int StackOrder => 60;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Shortcuts.CloseTheShortcutEditorFirst;

    private Rect2 Bounds
    {
        get
        {
            var free = app.FreeArea;
            var width = MathF.Min( Width, free.Width );
            var left = free.Left + (free.Width - width) / 2;
            var top = MathF.Max( free.Top, app.Size.Height * 0.25f );

            return new( left, top, left + width, top + 2 * Padding + (HasDragChoice ? DragRows + ExtraDragRows : 4) * Line );
        }
    }

    private ImmutableArray<ParsedChord> Chords => app.ShortcutChords( command );

    /// <summary>The chosen chip, kept on the keys there are: one of them, or Add after them.</summary>
    private int Choice => Math.Min( _choice, Chords.Length );

    /// <summary>The command's keys as they are now.</summary>
    private ImmutableArray<KeyChord> Keys => KeysOf( Chords );

    private bool IsChoosing => _mode is CaptureMode.Choosing;

    /// <summary>The chip under a press of the primary button while the chips show.</summary>
    private int? PressedChip => (_mode as CaptureMode.Choosing)?.Pressed;

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left && (ChipAt( point ) is not null || DragAt( point ) is not null) ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is InteractionCanceled )
        {
            app.Close( Id );

            return Outcome.Consumed;
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            return DragClick( button ) ?? Click( button );
        }

        if ( input is Scrolled scroll && IsChoosing )
        {
            Change( CaptureEvent.Wheel );
            _choice = Math.Clamp( Choice + Math.Sign( scroll.Steps ), 0, Chords.Length );

            return Outcome.Consumed;
        }

        if ( input is not KeyEvent { Pressed: true } key )
        {
            return input is KeyEvent or PointerButton ? Outcome.Consumed : Outcome.Ignored;
        }

        if ( HandleDragKey( key ) is { } drag )
        {
            return drag;
        }

        if ( key.Repeat && (!IsChoosing || !IsNavigation( key.Key )) )
        {
            return Outcome.Consumed;
        }

        if ( IsChoosing )
        {
            return Choose( key );
        }

        return RecordKey( key );
    }

    private Outcome RecordKey( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape )
        {
            Change( CaptureEvent.Escape );

            return Outcome.Consumed;
        }

        // A modifier alone waits for the key it goes with.
        if ( KeyChord.IsModifierKey( key.Key ) )
        {
            return Outcome.Consumed;
        }

        _refusal = app.ShortcutRefusal( command, key );
        if ( _refusal is not null )
        {
            return Outcome.Consumed;
        }

        var change = SaveRecording( key );
        if ( change.Effects.Any( effect => effect is SaveConfiguration ) )
        {
            app.Close( Id );
        }
        else
        {
            _refusal = app.Notice;
        }

        return change;
    }

    private static bool IsNavigation( KeyCode key ) =>
        key is KeyCode.ArrowLeft or KeyCode.ArrowUp or KeyCode.ArrowRight or KeyCode.ArrowDown or KeyCode.Tab or KeyCode.Home or KeyCode.End;

    private Outcome SaveRecording( KeyEvent key ) => _mode switch
    {
        CaptureMode.RecordingFromChips { Replacing: { } old } => app.ReplaceShortcut( command, old, key ),
        CaptureMode.RecordingFromChips => app.AddShortcut( command, key ),
        _ => app.SetShortcut( command, key )
    };

    /// <summary>A reload cannot save a recording against an older set of keys, even when only another chip changed.</summary>
    internal void RefreshBindings( ) => Change( new CaptureEvent.Reloaded( Keys ) );

    /// <summary>Takes a change of the mode, then closes the card, chooses the chip recorded for or changes the refusal, as the change says.</summary>
    private void Change( CaptureEvent change )
    {
        var step = _mode.After( change );
        _mode = step.Next;
        switch ( step.Work )
        {
            case CaptureWork.Close:
                app.Close( Id );

                break;
            case CaptureWork.Record when _mode is CaptureMode.RecordingFromChips recording:
                _choice = recording.Chip;
                _refusal = null;

                break;
            case CaptureWork.ForgetRefusal:
                _refusal = null;

                break;
            case CaptureWork.ChooseAgain:
                _refusal = app.UiText.Shortcuts.ShortcutsChangedChooseAKeyAgain;

                break;
        }
    }

    private static ImmutableArray<KeyChord> KeysOf( ImmutableArray<ParsedChord> chords ) => [.. chords.Select( chord => chord.Chord )];

    /// <summary>The arrows and Tab choose a chip, Enter or Space records a key for it, and Delete or Backspace takes the chosen key away.</summary>
    private Outcome Choose( KeyEvent key )
    {
        var count = Chords.Length;
        switch ( key.Key )
        {
            case KeyCode.Escape:
                Change( CaptureEvent.Escape );

                break;
            case KeyCode.ArrowLeft or KeyCode.ArrowUp:
            case KeyCode.Tab when key.Mods.HasFlag( Modifiers.Shift ):
                _choice = Math.Max( 0, Choice - 1 );

                break;
            case KeyCode.ArrowRight or KeyCode.ArrowDown or KeyCode.Tab:
                _choice = Math.Min( count, Choice + 1 );

                break;
            case KeyCode.Home:
                _choice = 0;

                break;
            case KeyCode.End:
                _choice = count;

                break;
            case KeyCode.Enter or KeyCode.Space:
                Change( new CaptureEvent.ChipChosen( Choice, Keys ) );

                break;
            case KeyCode.Delete or KeyCode.Backspace when Choice < count:
                return RemoveChosenShortcut( );
        }

        return Outcome.Consumed;
    }

    private Outcome RemoveChosenShortcut( )
    {
        var change = app.RemoveShortcut( command, Chords[Choice].Chord );
        _refusal = change.Effects.IsEmpty ? app.Notice : null;

        return change;
    }

    /// <summary>A click on a chip records a key for it once the button comes up over the same chip.</summary>
    private Outcome Click( PointerButton button )
    {
        var chip = ChipAt( button.Position );
        if ( button.Pressed )
        {
            Change( new CaptureEvent.ChipPressed( chip ) );
        }
        else
        {
            Change( new CaptureEvent.ChipReleased( chip, Keys ) );
        }

        return Outcome.Consumed;
    }

    /// <summary>The chip under <paramref name="point"/> while the chips show.</summary>
    private int? ChipAt( Point2 point )
    {
        if ( !IsChoosing )
        {
            return null;
        }

        var chips = Chips( Bounds );
        for ( var index = 0; index < chips.Length; index++ )
        {
            if ( chips[index].Bounds.Contains( point ) )
            {
                return chips[index].Index;
            }
        }

        return null;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var bounds = Bounds;
        var keys = app.ShortcutKeys( command );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutCapture, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKind.Panel, "" ) ) );
        var title = app.UiText.Shortcuts.ChangeTheShortcutFor( command.Label );
        string[] lines = _mode switch
        {
            CaptureMode.Choosing => [title, "", Choice < Chords.Length ? app.UiText.Shortcuts.ChangeHint : app.UiText.Shortcuts.AddFooter],
            CaptureMode.ReplaceOnly => [title, CurrentShortcutDescription( keys ), app.UiText.Shortcuts.PressTheNewShortcutEscapeCancels],
            _ => [title, ReplacementDescription( ), app.UiText.Shortcuts.PressTheNewShortcutEscapeGoesBack]
        };

        for ( var index = 0; index < lines.Length; index++ )
        {
            if ( lines[index].Length > 0 )
            {
                builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutCaptureLine, index ), Row( bounds, index ), NodeSpace.Screen,
                    new WidgetVisual( index == 0 ? WidgetKind.Label : WidgetKind.Hint, lines[index] ) ) );
            }
        }

        if ( IsChoosing )
        {
            var chips = Chips( bounds );
            for ( var index = 0; index < chips.Length; index++ )
            {
                var chip = chips[index];
                builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutCaptureChip, chip.Index ), chip.Bounds, NodeSpace.Screen,
                    new WidgetVisual( WidgetKind.Button, chip.Label, Focused: chip.Index == Choice, Pressed: chip.Index == PressedChip )
                    {
                        Look = WidgetLook.Pill,
                        Centered = true
                    } ) );
            }
        }

        BuildDrags( builder, bounds, keys );

        if ( _refusal is { } refusal )
        {
            var row = HasDragChoice ? RefusalRow + ExtraDragRows : 3;
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.ShortcutCaptureRefusal, 0 ), Row( bounds, row ), NodeSpace.Screen,
                new WidgetVisual( WidgetKind.Label, refusal ) { Destructive = true } ) );
        }
    }

    private static Rect2 Row( Rect2 bounds, int index ) => new( bounds.Left + Padding, bounds.Top + Padding + index * Line, bounds.Right - Padding,
        bounds.Top + Padding + (index + 1) * Line );

    private string ReplacementDescription( )
    {
        if ( _mode is not CaptureMode.RecordingFromChips { Replacing: { } old } )
        {
            return app.UiText.Shortcuts.AddingAShortcut;
        }

        var binding = Chords.FirstOrDefault( chord => chord.Chord == old );

        return app.UiText.Shortcuts.Replacing( binding.Display );
    }

    public long? NextDeadline( long now ) => null;



}

/// <summary>
/// What the shortcut card does: it takes the next key in place of the one key a command has, or as its first; it shows a command's keys
/// as chips to choose one, with the chip a press is on; or it takes the next key for a chip, in place of that chip's key or after the
/// others. Each recording keeps the keys it started from, so a reload that changed them sends the card back to the chips. A press on a
/// chip belongs to choosing only. <see cref="After"/> is the only transition, and says what the card does besides; a pair that does not
/// apply leaves the mode as it was, since a throw on the owner thread hides the overlay.
/// </summary>
internal abstract record CaptureMode
{
    /// <summary>A command with two keys or more starts on its chips; one with fewer takes the next key in place of what it has.</summary>
    internal static CaptureMode For( ImmutableArray<KeyChord> chords ) => chords.Length > 1 ? new Choosing( null ) : new ReplaceOnly( chords );

    internal CaptureStep After( CaptureEvent change ) => (this, change) switch
    {
        (Choosing, CaptureEvent.ChipPressed pressed ) => new( new Choosing( pressed.Chip ) ),
        (Choosing { Pressed: { } chip }, CaptureEvent.ChipReleased released ) when released.Chip == chip => Record( chip, released.Chords ),
        (Choosing, CaptureEvent.ChipReleased or CaptureEvent.Wheeled ) => new( new Choosing( null ) ),
        (Choosing, CaptureEvent.ChipChosen chosen ) => Record( chosen.Chip, chosen.Chords ),
        (Choosing or ReplaceOnly, CaptureEvent.Escaped ) => new( this, CaptureWork.Close ),
        (RecordingFromChips, CaptureEvent.Escaped ) => new( new Choosing( null ), CaptureWork.ForgetRefusal ),
        (ReplaceOnly replacing, CaptureEvent.Reloaded reloaded ) when IsChanged( replacing.Recorded, reloaded.Chords ) => ChooseAgain( ),
        (RecordingFromChips recording, CaptureEvent.Reloaded reloaded ) when IsChanged( recording.Recorded, reloaded.Chords ) => ChooseAgain( ),
        _ => new( this )
    };

    private static CaptureStep Record( int chip, ImmutableArray<KeyChord> chords ) => new( new RecordingFromChips( chip, chords ), CaptureWork.Record );

    /// <summary>A reload cannot save a recording against an older set of keys, even when only another chip changed.</summary>
    private static CaptureStep ChooseAgain( ) => new( new Choosing( null ), CaptureWork.ChooseAgain );

    private static bool IsChanged( ImmutableArray<KeyChord> recorded, ImmutableArray<KeyChord> chords ) => !recorded.SequenceEqual( chords );

    /// <summary>The next key replaces every key the command has, which were <paramref name="Recorded"/> when the card opened.</summary>
    internal sealed record ReplaceOnly( ImmutableArray<KeyChord> Recorded ) : CaptureMode;

    /// <summary>The chips show, and <paramref name="Pressed"/> is the chip under a press of the primary button, if any.</summary>
    internal sealed record Choosing( int? Pressed ) : CaptureMode;

    /// <summary>
    /// The next key goes on <paramref name="Chip"/> of the keys <paramref name="Recorded"/> when it was chosen: in place of that key, or
    /// after them all when the chip is Add.
    /// </summary>
    internal sealed record RecordingFromChips( int Chip, ImmutableArray<KeyChord> Recorded ) : CaptureMode
    {
        /// <summary>The key the next key replaces, or none when it adds one.</summary>
        internal KeyChord? Replacing => Chip < Recorded.Length ? Recorded[Chip] : null;
    }
}

/// <summary>The mode after a change, and what the card does besides.</summary>
internal readonly record struct CaptureStep( CaptureMode Next, CaptureWork Work = CaptureWork.None );

/// <summary>What the shortcut card does after a change of its mode.</summary>
internal enum CaptureWork
{
    None,

    /// <summary>The card closes.</summary>
    Close,

    /// <summary>A recording for a chip began: that chip is chosen and a refusal shown goes.</summary>
    Record,

    /// <summary>The card went back to its chips: a refusal shown goes.</summary>
    ForgetRefusal,

    /// <summary>A reload changed the keys under a recording: the card says to choose a key again.</summary>
    ChooseAgain
}

/// <summary>What happens to the shortcut card's mode.</summary>
internal abstract record CaptureEvent
{
    internal static readonly CaptureEvent Wheel = new Wheeled( );

    internal static readonly CaptureEvent Escape = new Escaped( );

    /// <summary>The primary button went down, on <see cref="Chip"/> or on no chip.</summary>
    internal sealed record ChipPressed( int? Chip ) : CaptureEvent;

    /// <summary>The primary button went up, over <see cref="Chip"/> or over no chip; <see cref="Chords"/> are the command's keys now.</summary>
    internal sealed record ChipReleased( int? Chip, ImmutableArray<KeyChord> Chords ) : CaptureEvent;

    /// <summary>Enter or Space chose <see cref="Chip"/> to record a key for; <see cref="Chords"/> are the command's keys now.</summary>
    internal sealed record ChipChosen( int Chip, ImmutableArray<KeyChord> Chords ) : CaptureEvent;

    /// <summary>The wheel moved the choice.</summary>
    internal sealed record Wheeled : CaptureEvent;

    /// <summary>Escape was pressed.</summary>
    internal sealed record Escaped : CaptureEvent;

    /// <summary>The configuration was applied again; <see cref="Chords"/> are the command's keys now.</summary>
    internal sealed record Reloaded( ImmutableArray<KeyChord> Chords ) : CaptureEvent;
}

/// <summary>A command's keys and changing them, the drag modifiers of the tools, and the notice a refused change told.</summary>
internal interface IShortcutEdits
{
    string? ShortcutRefusal( CommandDef command, KeyEvent key );

    Outcome SetShortcut( CommandDef command, KeyEvent key );

    Outcome AddShortcut( CommandDef command, KeyEvent key );

    Outcome ReplaceShortcut( CommandDef command, KeyChord old, KeyEvent key );

    Outcome RemoveShortcut( CommandDef command, KeyChord chord );

    /// <summary>A command's keys, in the order the palette shows them.</summary>
    ImmutableArray<ParsedChord> ShortcutChords( CommandDef command );

    /// <summary>A command's keys as the palette shows them, or empty with none.</summary>
    string ShortcutKeys( CommandDef command );

    Outcome ChooseToolDrag( CommandDef command, DragModifier modifier );

    DrawingConfig DrawingConfig { get; }

    string? Notice { get; }
}

/// <summary>What shortcut capture uses.</summary>
internal interface IShortcutCaptureContext : IPanelBasics, IPanelPlacement, IPanelCommands, IShortcutEdits
{
}

file static class LocalNames
{
    internal const string ShortcutCapture = "shortcut-capture";

    internal const string ShortcutCaptureChip = "shortcut-capture:chip";

    internal const string ShortcutCaptureLine = "shortcut-capture:line";

    internal const string ShortcutCaptureRefusal = "shortcut-capture:refusal";
}
