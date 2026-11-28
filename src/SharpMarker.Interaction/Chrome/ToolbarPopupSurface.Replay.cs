using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Replay;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private string ReplayTitle
    {
        get
        {
            var text = App.UiText.Popup.Chrome;

            return _pane switch
            {
                ChromeMenuNames.ReplayScope => text.ReplayScopeTitle,
                ChromeMenuNames.ReplayRange => text.ReplayRangeTitle,
                ChromeMenuNames.ReplayFormat => text.ReplayFormatTitle,
                ChromeMenuNames.ReplaySpeed => text.ReplaySpeedTitle,
                ChromeMenuNames.ReplayPacing => text.ReplayPacingTitle,
                ChromeMenuNames.ReplayHoldFirst => text.ReplayHoldFirstTitle,
                ChromeMenuNames.ReplayHoldLast => text.ReplayHoldLastTitle,
                ChromeMenuNames.ReplaySize => text.ReplaySizeTitle,
                ChromeMenuNames.ReplayLivePage => text.ReplayLivePageTitle,
                ChromeMenuNames.ReplayTransition => text.ReplayTransitionTitle,
                ChromeMenuNames.ReplayKeys => text.ReplayKeysTitle,
                _ => text.ReplayMoreTitle
            };
        }
    }

    private void AddReplayRows( List<Widget> rows )
    {
        if ( App.Replay is not { } player )
        {
            return;
        }

        switch ( _pane )
        {
            case ChromeMenuNames.ReplayScope:
                AddChoices( rows, ChromeMenuNames.ReplayChooseScope, player.Scope, App.UiText.Popup.Chrome.ReplayScopeName );

                break;
            case ChromeMenuNames.ReplayRange:
                AddReplayRangeRows( rows, player );

                break;
            case ChromeMenuNames.ReplayKeys:
                AddReplayKeyRows( rows );

                break;
            case ChromeMenuNames.ReplayFormat:
                AddChoices( rows, ChromeMenuNames.ReplayChooseFormat, player.Format, format => format.ToString( ).ToUpperInvariant( ) );

                break;
            case ChromeMenuNames.ReplaySpeed:
                AddChoices( rows, ChromeMenuNames.ReplayChooseSpeed, player.Speed, App.UiText.Popup.Chrome.ReplaySpeedName );

                break;
            default:
                AddReplayOptionRows( rows );

                break;
        }
    }

    /// <summary>The keys of the bar, as plain rows: there is nothing to choose, and the replay goes on behind them.</summary>
    private void AddReplayKeyRows( List<Widget> rows )
    {
        foreach ( var (action, keys) in App.UiText.Popup.Chrome.ReplayKeys )
        {
            rows.Add( new Caption( action ) { Label = action, Shortcut = keys } );
        }
    }

    private void AddChoices<T>( List<Widget> rows, string prefix, T current, Func<T, string> label ) where T : struct, Enum
    {
        foreach ( var choice in Enum.GetValues<T>( ) )
        {
            AddChromeToggle( rows, prefix + choice, label( choice ), EqualityComparer<T>.Default.Equals( choice, current ) );
        }
    }

    private void AddSeconds( List<Widget> rows, string prefix, int[] choices, int current )
    {
        foreach ( var seconds in choices )
        {
            var value = seconds.ToString( System.Globalization.CultureInfo.InvariantCulture );
            AddChromeToggle( rows, prefix + value, App.UiText.Popup.Chrome.ReplaySeconds( seconds ), seconds == current );
        }
    }

    private void AddReplayRangeRows( List<Widget> rows, ReplayPlayer player )
    {
        var text = App.UiText.Popup.Chrome;
        var settings = player.Settings;
        foreach ( var range in Enum.GetValues<ReplayRange>( ) )
        {
            if ( IsOfferedRange( range, player ) )
            {
                var label = text.ReplayRangeName( range, settings.LastSteps, settings.LastMinutes );
                AddChromeToggle( rows, ChromeMenuNames.ReplayChooseRange + range, label, range == player.Range );
            }
        }
    }

    /// <summary>A range the page has nothing for stays out of the menu; Custom shows only once the handles made one.</summary>
    private static bool IsOfferedRange( ReplayRange range, ReplayPlayer player ) =>
        range == player.Range || ReplayRanges.Has( range, player.Timeline );

    private void AddReplayOptionRows( List<Widget> rows )
    {
        var text = App.UiText.Popup.Chrome;
        var drawing = App.Config.Drawing;
        switch ( _pane )
        {
            case ChromeMenuNames.ReplayPacing:
                AddChoices( rows, ChromeMenuNames.ReplayChoosePacing, drawing.ReplayPacing, text.ReplayPacingName );

                break;
            case ChromeMenuNames.ReplayHoldFirst:
                AddSeconds( rows, ChromeMenuNames.ReplayChooseHoldFirst, ChromeMenuNames.ReplayHoldFirstChoices, drawing.ReplayHoldFirstSeconds );

                break;
            case ChromeMenuNames.ReplayHoldLast:
                AddSeconds( rows, ChromeMenuNames.ReplayChooseHoldLast, ChromeMenuNames.ReplayHoldLastChoices, drawing.ReplayHoldLastSeconds );

                break;
            case ChromeMenuNames.ReplaySize:
                AddChoices( rows, ChromeMenuNames.ReplayChooseSize, drawing.ReplaySize, text.ReplaySizeName );

                break;
            case ChromeMenuNames.ReplayLivePage:
                AddChoices( rows, ChromeMenuNames.ReplayChooseLivePage, drawing.ReplayLivePage, text.ReplayLivePageName );

                break;
            case ChromeMenuNames.ReplayTransition:
                AddChoices( rows, ChromeMenuNames.ReplayChooseTransition, drawing.ReplayPageTransition, text.ReplayTransitionName );

                break;
            default:
                AddReplayMoreRows( rows );

                break;
        }
    }

    /// <summary>Each option with its value, so the menu reads as what will happen; its row opens the choices, and the rest is in Settings.</summary>
    private void AddReplayMoreRows( List<Widget> rows )
    {
        var text = App.UiText.Popup.Chrome;
        var drawing = App.Config.Drawing;
        AddReplayOption( rows, ChromeMenuNames.ReplayPacing, text.ReplayPacingTitle, text.ReplayPacingName( drawing.ReplayPacing ) );
        AddReplayOption( rows, ChromeMenuNames.ReplayHoldFirst, text.ReplayHoldFirstTitle, text.ReplaySeconds( drawing.ReplayHoldFirstSeconds ) );
        AddReplayOption( rows, ChromeMenuNames.ReplayHoldLast, text.ReplayHoldLastTitle, text.ReplaySeconds( drawing.ReplayHoldLastSeconds ) );
        AddReplayOption( rows, ChromeMenuNames.ReplaySize, text.ReplaySizeTitle, text.ReplaySizeName( drawing.ReplaySize ) );
        AddReplayOption( rows, ChromeMenuNames.ReplayLivePage, text.ReplayLivePageTitle, text.ReplayLivePageName( drawing.ReplayLivePage ) );
        AddReplayOption( rows, ChromeMenuNames.ReplayTransition, text.ReplayTransitionTitle, text.ReplayTransitionName( drawing.ReplayPageTransition ) );
        AddChromeToggle( rows, ChromeMenuNames.ReplayToggleAnimate, text.ReplayAnimateStrokes, drawing.ReplayAnimateStrokes );
        rows.Add( new Separator( TokenNames.Style ) );
        AddChromeButton( rows, ChromeMenuNames.Settings + ChromeMenuNames.ReplayMore, text.ReplaySettingsLink );
    }

    private void AddReplayOption( List<Widget> rows, string pane, string title, string value ) =>
        rows.Add( new Button( pane, WidgetCommands.Pane + pane ) { Label = App.UiText.Popup.Chrome.ReplayOption( title, value ) } );
}
