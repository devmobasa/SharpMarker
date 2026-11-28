using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// A place setting drawn as a miniature screen: each place is a slot, the chosen one accent with a check, and the place is echoed as
/// text below. The other chrome shows faintly where the draft puts it, and a place where this chrome would move aside for other chrome
/// says so. Tab reaches the chosen place, the arrow keys move between places, and Enter, Space or a click chooses one.
/// </summary>
internal sealed class PositionPicker : StackPanel
{
    internal const string PlaceInfix = "_place_";

    internal const string EchoSuffix = "_echo";

    internal const string HintSuffix = "_hint";

    private const double Gap = 6;

    private static double EchoFontSize => CompanionTheme.Type.Body.Size;

    private static double HintFontSize => CompanionTheme.Type.Description.Size;

    private const double CheckWidth = 10;

    private const double CheckHeight = 8;

    private const double CheckThickness = 1.75;

    private static readonly Geometry CheckGeometry = Geometry.Parse( "M 1 4.5 L 3.75 7.25 L 9 1.5" );

    private readonly ScreenChrome _subject;

    private readonly IReadOnlyList<PickerPlace> _places;

    private readonly Func<string?, string> _caption;

    private readonly PositionPickerText _text;

    private readonly Dictionary<PickerPlace, RadioButton> _slots = [];

    private readonly MiniatureScreen _screen;

    private readonly TextBlock _echo;

    private readonly TextBlock _hint;

    private string? _chosen;

    /// <param name="name">Names the picker; its places, echo and hint are named after it.</param>
    /// <param name="subject">The chrome whose place this sets.</param>
    /// <param name="places">The places on offer.</param>
    /// <param name="caption">The name of a place, as the choice captions give it.</param>
    /// <param name="choose">Receives the chosen place's value.</param>
    internal PositionPicker( string name, ScreenChrome subject, IReadOnlyList<PickerPlace> places, Func<string?, string> caption, PositionPickerText text,
        Action<string> choose )
    {
        _subject = subject;
        _places = places;
        _caption = caption;
        _text = text;
        Name = name;
        Spacing = Gap;
        Width = SettingsTheme.ControlWidth;
        Focusable = true;
        IsTabStop = false;
        _screen = new MiniatureScreen( name, text );
        KeyboardNavigation.SetTabNavigation( _screen.Surface, KeyboardNavigationMode.Once );
        foreach ( var place in places )
        {
            var slot = Slot( name + PlaceInfix + place.Token, caption( place.Token ) );
            slot.Click += ( _, _ ) => choose( place.Token );
            MiniatureScreen.Place( slot, PositionMiniature.Place( subject, place ) );
            _slots.Add( place, slot );
            _screen.Surface.Children.Add( slot );
        }

        _echo = new TextBlock { Name = name + EchoSuffix, FontSize = EchoFontSize, TextWrapping = TextWrapping.Wrap };
        _hint = new TextBlock
        {
            Name = name + HintSuffix,
            FontSize = HintFontSize,
            Foreground = CompanionTheme.Brushes.TextMuted,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false
        };

        Children.Add( _screen );
        Children.Add( _echo );
        Children.Add( _hint );
        AddHandler( KeyDownEvent, OnArrow, RoutingStrategies.Tunnel );
    }

    /// <summary>
    /// Shows the place the setting holds and the other chrome where <paramref name="config"/> puts it, without reporting an edit. Each
    /// place says what it would move aside for, and the chosen place's hint shows below its name.
    /// </summary>
    internal void Show( string? token, AppConfig config )
    {
        _chosen = token;
        var ghosts = PositionMiniature.Ghosts( config, _subject );
        _screen.ShowGhosts( ghosts, ChosenBounds( ) );
        string? chosenHint = null;
        foreach ( var (place, slot) in _slots )
        {
            var hint = Hint( PositionMiniature.MovesAsideFor( _subject, PositionMiniature.Place( _subject, place ), ghosts ) );
            var isChosen = place.Token == token;
            slot.IsChecked = isChosen;
            AutomationProperties.SetHelpText( slot, hint );
            if ( isChosen )
            {
                chosenHint = hint;
                KeyboardNavigation.SetTabOnceActiveElement( _screen.Surface, slot );
            }
        }

        _echo.Text = _caption( token );
        _hint.Text = chosenHint;
        _hint.IsVisible = chosenHint is not null;
    }

    /// <summary>
    /// Focus given to the picker itself, by a search result, a reset or a language switch, goes on to the chosen place once that focus
    /// change completes, so the caller sees the setting focused. A redirect within the change would report it as refused.
    /// </summary>
    protected override void OnGotFocus( FocusChangedEventArgs e )
    {
        base.OnGotFocus( e );
        if ( ReferenceEquals( e.Source, this ) )
        {
            var method = e.NavigationMethod;
            Dispatcher.UIThread.Post( ( ) => PassFocusOn( method ), DispatcherPriority.Input );
        }
    }

    /// <summary>Moves the focus from the picker to its chosen place, unless it went elsewhere meanwhile.</summary>
    private void PassFocusOn( NavigationMethod method )
    {
        if ( IsFocused && ChosenSlot( ) is { } slot )
        {
            slot.Focus( method );
        }
    }

    /// <summary>Leaving the picker makes the chosen place the one Tab comes back to, wherever the arrow keys left the focus.</summary>
    protected override void OnLostFocus( FocusChangedEventArgs e )
    {
        base.OnLostFocus( e );
        if ( IsOutside( e.NewFocusedElement ) )
        {
            KeyboardNavigation.SetTabOnceActiveElement( _screen.Surface, ChosenSlot( ) );
        }
    }

    private bool IsOutside( IInputElement? element ) => element is not Visual visual || !this.IsVisualAncestorOf( visual );

    private static bool IsPlainArrow( KeyEventArgs args ) => args.KeyModifiers == KeyModifiers.None && PickerPlaces.IsArrow( args.Key );

    private RadioButton? ChosenSlot( ) => _slots.FirstOrDefault( pair => pair.Key.Token == _chosen ).Value;

    private Rect? ChosenBounds( )
    {
        var chosen = _places.FirstOrDefault( place => place.Token == _chosen );
        if ( chosen is null )
        {
            return null;
        }

        return PositionMiniature.Place( _subject, chosen );
    }

    /// <summary>The arrow keys move the focus between places; they choose nothing, and they never move the focus out of the picker.</summary>
    private void OnArrow( object? sender, KeyEventArgs args )
    {
        if ( !IsPlainArrow( args ) || FocusedPlace( ) is not { } from )
        {
            return;
        }

        args.Handled = true;
        if ( PickerPlaces.Neighbour( _places, from, args.Key ) is { } next )
        {
            _slots[next].Focus( NavigationMethod.Directional );
        }
    }

    private PickerPlace? FocusedPlace( ) => _slots.FirstOrDefault( pair => pair.Value.IsFocused ).Key;

    private string? Hint( ScreenChrome? movesAsideFor ) => movesAsideFor switch
    {
        ScreenChrome.Toolbar => _text.AsideForToolbar,
        ScreenChrome.ZoomPill => _text.AsideForZoomPill,
        ScreenChrome.StatusBar => _text.AsideForStatusBar,
        ScreenChrome.InputHud => _text.AsideForInputHud,
        _ => null
    };

    private static RadioButton Slot( string name, string caption )
    {
        var slot = new RadioButton { Name = name, Theme = SettingsTheme.PositionSlot };
        slot.Content = Check( slot );
        AutomationProperties.SetName( slot, caption );
        ToolTip.SetTip( slot, caption );

        return slot;
    }

    /// <summary>The check on the chosen place, drawn in the slot's foreground, which only the chosen place makes visible.</summary>
    private static Path Check( RadioButton slot )
    {
        var check = new Path
        {
            Data = CheckGeometry,
            Width = CheckWidth,
            Height = CheckHeight,
            Stretch = Stretch.Uniform,
            StrokeThickness = CheckThickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };

        check.Bind( Shape.StrokeProperty, slot.GetObservable( TemplatedControl.ForegroundProperty ) );

        return check;
    }
}
