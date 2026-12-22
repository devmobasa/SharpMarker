using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    private TimeSpan TimerLength => TimeSpan.FromMinutes( State.Config.Overlay.TimerMinutes );

    /// <summary>Shows the timer and starts it the first time; hiding it leaves it running, unseen.</summary>
    private Outcome TogglePresenterTimer( )
    {
        var timer = _owner.Timer;
        if ( timer.Shown )
        {
            timer.Hide( );

            return Outcome.Consumed;
        }

        timer.Show( );
        if ( !timer.Started )
        {
            timer.Reset( TimerLength );
            timer.Start( );
        }

        return Outcome.Consumed;
    }

    private Outcome PausePresenterTimer( )
    {
        var timer = _owner.Timer;
        if ( timer.Running )
        {
            timer.Pause( );

            return Outcome.Consumed;
        }

        if ( !timer.Started )
        {
            timer.Reset( TimerLength );
        }

        timer.Show( );
        timer.Start( );

        return Outcome.Consumed;
    }

    private Outcome ResetPresenterTimer( )
    {
        _owner.Timer.Reset( TimerLength );

        return Outcome.Consumed;
    }

    /// <summary>A new length is remembered, and a timer given one starts over, stopped.</summary>
    internal Outcome SetTimerMinutes( int minutes )
    {
        var overlay = State.Config.Overlay with { TimerMinutes = minutes };
        State.Config = State.Config with { Overlay = overlay.Normalize( ) };
        _owner.Timer.Reset( TimerLength );

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }

    internal Outcome PromptTimerMinutes( )
    {
        var present = State.Config.Overlay.TimerMinutes;
        var length = new NameRequest( _owner.UiText.Prompt.TimerMinutesLabel, _owner.UiText.Popup.Chrome.TimerPrompt,
            present.ToString( CultureInfo.InvariantCulture ) )
        {
            Validate = value => Minutes( value ) is not null
        };

        return OpenPrompt( LocalTimerNames.Minutes, length, value => SetTimerMinutes( Minutes( value ) ?? present ) );
    }

    private static int? Minutes( string value )
    {
        var parsed = int.TryParse( value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes );

        return parsed && minutes is >= PresenterTimerLimits.MinimumMinutes and <= PresenterTimerLimits.MaximumMinutes ? minutes : null;
    }

    internal Outcome PlaceTimer( BadgePosition position )
    {
        State.Config = State.Config with { Overlay = State.Config.Overlay with { TimerPosition = position } };
        State.StatusBarOptions = State.StatusBarOptions with { TimerPosition = position };

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }

    /// <summary>With <c>overlay.timerStartsWithPresenter</c>, entering Presenter mode starts the timer from full.</summary>
    internal void StartPresenterTimer( )
    {
        if ( !State.Config.Overlay.TimerStartsWithPresenter )
        {
            return;
        }

        _owner.Timer.Reset( TimerLength );
        _owner.Timer.Show( );
        _owner.Timer.Start( );
    }

    private void PausePresenterTimerOnLeaving( )
    {
        if ( State.Config.Overlay.TimerStartsWithPresenter )
        {
            _owner.Timer.Pause( );
        }
    }
}

file static class LocalTimerNames
{
    internal const string Minutes = "timer-minutes";
}
