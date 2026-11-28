using SharpMarker.Config;
using SharpMarker.Interaction.Commands;

namespace SharpMarker.Interaction.Notices;

/// <summary>
/// The shortcut coach: a command run three times in a row the long way queues a tip for its key, which shows once the panels close and
/// the hands are free, at most two a run, three ever and ninety seconds apart, and none once one is acknowledged.
/// </summary>
internal sealed partial class Onboarding
{
    private CommandId? _streak;

    private int _uses;

    private int _tipsThisRun;

    /// <summary>When the next tip may show, ninety seconds after the last.</summary>
    private long? _nextTip;

    private CommandDef? _tip;

    private bool Coaching => Arrived && Hints && !Touring && _saved is { TipsAcknowledged: false, TipsShown: < TipsEver } && _tipsThisRun < TipsPerRun;

    /// <summary>Whether there is anything to suggest for a command: its own key, or else searching for it in the palette.</summary>
    private bool CanSuggest( CommandDef command ) => Key( command.Name ) is not null || Key( CommandNames.OpenCommandPalette ) is not null;

    /// <summary>
    /// A command ran. A run the long way counts towards a tip for its key, or for the palette if it has none, and a run by key ends the
    /// count and drops a tip waiting for it, as the key is known.
    /// </summary>
    internal void Used( CommandDef command, bool slow, bool fromPalette = false )
    {
        LearnCommand( command );
        if ( command.Name == CommandNames.OpenCommandPalette && _saved.PaletteOpens < PaletteHintOpens )
        {
            _saved = _saved with { PaletteOpens = _saved.PaletteOpens + 1 };
            _dirty = true;
        }

        if ( !slow && _tip?.Id == command.Id )
        {
            _tip = null;
        }

        // A run while no tip may show counts for nothing, but it still breaks a run of the long way.
        if ( !Coaching )
        {
            (_streak, _uses) = (null, 0);

            return;
        }

        if ( !slow )
        {
            if ( _streak == command.Id )
            {
                (_streak, _uses) = (null, 0);
            }

            return;
        }

        if ( _streak != command.Id )
        {
            (_streak, _uses) = (command.Id, 0);
        }

        if ( ++_uses < TipStreak )
        {
            return;
        }

        (_streak, _uses) = (null, 0);

        // Someone who ran it from the palette has already found the palette, and only its key would be news.
        var knowsTheWay = fromPalette && Key( command.Name ) is null;
        if ( !knowsTheWay && command.Specification.Bindable && CanSuggest( command ) && (_nextTip is not { } next || State.Clock.Timestamp >= next) )
        {
            _tip = command;
        }
    }

    private void SettleShortcutTip( )
    {
        // The key is read again: a reload may have taken it away since the tip was queued, and then there is nothing to suggest.
        if ( _tip is { } waiting && !CanSuggest( waiting ) )
        {
            _tip = null;
        }

        if ( _tip is { } tip && Coaching && TipShown && Quiet && !HasTip && CanSuggest( tip ) )
        {
            _tip = null;
            _tipsThisRun++;
            _nextTip = State.Clock.After( TipCooldown );
            _saved = _saved with { TipsShown = _saved.TipsShown + 1 };
            _dirty = true;
            State.Surfaces.Remove( ShortcutTipSurface.SurfaceId );
            State.Surfaces.Push( new ShortcutTipSurface( this, tip.Id ) );
        }
    }

    /// <summary>"Got it" on a tip: no more tips, in this run or any other.</summary>
    internal void Acknowledge( )
    {
        _saved = _saved with { TipsAcknowledged = true };
        _dirty = true;
        State.Surfaces.Remove( ShortcutTipSurface.SurfaceId );
    }

    internal void CloseTip( ) => State.Surfaces.Remove( ShortcutTipSurface.SurfaceId );
}
