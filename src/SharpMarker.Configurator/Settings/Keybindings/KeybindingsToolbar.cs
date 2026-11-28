using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>What the toolbar's controls tell the page.</summary>
internal sealed record ToolbarCallbacks(
    Action Changed,
    Action FindRequested,
    Action FindCleared,
    Action<CommandCategoryId> CategoryRequested,
    Action<bool> ResetRequested,
    Action ResetConfirmed,
    Action ResetCancelled,
    Action CopyPath,
    Action CopyChanged );

/// <summary>
/// The Keybindings page's header: a search box with a "Find by shortcut" button and the chord it found as a removable token,
/// the All, Modified, Conflicts and Unbound filters with their counts, chips that scroll to a category, and the two reset
/// actions, each of which asks for confirmation with a separate button before it acts.
/// </summary>
internal sealed partial class KeybindingsToolbar
{
    private readonly ConfiguratorText _text;

    private const double SearchGlyphMargin = 8;

    private const double ToolbarSpacing = 12;

    private readonly ToolbarCallbacks _callbacks;

    private readonly TextBox _search = new( );

    private readonly Button _find;

    private readonly TextBlock _prompt = new( );

    private readonly Border _token = new( );

    private readonly Dictionary<KeybindingFilter, ToggleButton> _segments = [];

    private readonly Dictionary<KeybindingFilter, TextBlock> _counts = [];

    private readonly Dictionary<KeybindingFilter, string> _labels = [];

    private readonly WrapPanel _categories = new( ) { ItemSpacing = CompanionTheme.Metrics.Unit, LineSpacing = CompanionTheme.Metrics.Unit };

    private readonly Dictionary<CommandCategoryId, Button> _categoryButtons = [];

    /// <summary>The search text the page last heard about. The text box reports a change a moment after it happens, so text set in code is not news.</summary>
    private string _heard = "";

    internal KeybindingsToolbar( string search, IEnumerable<CommandCategoryId> categories, ToolbarCallbacks callbacks, ConfiguratorText text )
    {
        _text = text;
        _callbacks = callbacks;
        _resetShown = Action( KeybindingNames.ResetShown, text.Keybindings.ResetShown, CompanionTheme.Kit.SecondaryButton );
        _resetAll = new MenuItem { Name = KeybindingNames.ResetAll, Header = text.Keybindings.ResetAllMenu };
        _confirm = Action( KeybindingNames.ResetConfirm, text.Keybindings.Reset, CompanionTheme.Kit.PrimaryButton );
        _cancel = Action( KeybindingNames.ResetCancel, text.Keybindings.Cancel, CompanionTheme.Kit.SecondaryButton );
        _heard = search;
        _find = KeybindingTheme.IconButton( KeybindingNames.Find, text.Keybindings.Find, KeybindingTheme.KeyboardGeometry );
        View = new StackPanel { Spacing = ToolbarSpacing };
        View.Children.Add( Search( search ) );
        View.Children.Add( Controls( ) );
        foreach ( var category in categories )
        {
            AddCategory( category );
        }

        View.Children.Add( _categories );
    }

    internal StackPanel View { get; }

    internal KeybindingFilter Filter { get; private set; }

    internal string SearchText => _search.Text ?? "";

    internal Button FindButton => _find;

    internal void RestoreFilter( KeybindingFilter filter )
    {
        Filter = filter;
        SelectSegment( );
    }

    /// <summary>Sets the search text without telling the page, for when the page itself clears its filters.</summary>
    internal void ClearFilters( )
    {
        _heard = "";
        _search.Text = "";
        Filter = KeybindingFilter.All;
        SelectSegment( );
        SetFind( null );
    }

    private TextBox Search( string text )
    {
        _search.Name = KeybindingNames.Search;
        _search.Text = text;
        _search.PlaceholderText = _text.Keybindings.SearchPlaceholder;
        var glyph = AboutIcons.Search( );
        glyph.Stroke = CompanionTheme.Brushes.TextFaint;
        glyph.Margin = new Thickness( SearchGlyphMargin, 0, 0, 0 );
        _search.InnerLeftContent = glyph;
        _prompt.Name = KeybindingNames.FindPrompt;
        _prompt.FontSize = CompanionTheme.Type.Body.Size;
        _prompt.FontWeight = CompanionTheme.Type.BodyStrong.Weight;
        _prompt.Foreground = CompanionTheme.Brushes.TextAccent;
        _prompt.VerticalAlignment = VerticalAlignment.Center;
        _prompt.IsVisible = false;
        _token.IsVisible = false;
        _find.Click += ( _, _ ) => _callbacks.FindRequested( );
        _search.InnerRightContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness( 0, 0, 2, 0 ),
            Children = { _prompt, _token, _find }
        };

        SettingsLayout.Labelled( _search, _text.Keybindings.Search );
        _search.TextChanged += ( _, _ ) => Typed( );

        return _search;
    }

    private void Typed( )
    {
        if ( SearchText == _heard )
        {
            return;
        }

        _heard = SearchText;
        _callbacks.Changed( );
    }

    /// <summary>Shows the chord that "Find by shortcut" filtered by as a token in the search box, or removes the token when it is null.</summary>
    internal void SetFind( string? chord )
    {
        _token.IsVisible = chord is not null;
        _token.Child = null;
        if ( chord is null )
        {
            return;
        }

        var clear = KeybindingTheme.IconButton( KeybindingNames.FindClear, _text.Keybindings.ClearFind, KeybindingTheme.CloseGeometry );
        clear.Width = 20;
        clear.Height = 20;
        clear.Margin = new Thickness( 0, 0, 3, 0 );
        clear.Click += ( _, _ ) => _callbacks.FindCleared( );

        var keys = KeybindingTheme.KeycapText( MouseButtonNames.ToLabel( chord ) );
        keys.Margin = new Thickness( 8, 0, 4, 0 );
        var content = new StackPanel { Orientation = Orientation.Horizontal, Children = { keys, clear } };
        var keycap = KeybindingTheme.Keycap( content, accent: true );
        keycap.Name = KeybindingNames.FindToken;
        keycap.Height = 24;
        AutomationProperties.SetName( keycap, _text.Keybindings.ShowingChord( MouseButtonNames.ToLabel( chord ) ) );
        _token.Child = keycap;
    }

    /// <summary>Shows the prompt or preview while "Find by shortcut" records, or hides it when the text is null.</summary>
    internal void SetFindPrompt( string? text )
    {
        _prompt.Text = text ?? "";
        _prompt.IsVisible = text is not null;
        _find.Foreground = text is null ? CompanionTheme.Brushes.TextMuted : CompanionTheme.Brushes.TextAccent;
    }
}
