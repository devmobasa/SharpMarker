using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator;

/// <summary>
/// What a language switch carries from the pages built in the old words to the pages built in the new: the raw text a setting editor holds
/// that the configuration never took, the drafts of the pages that keep their own, and the name of the control that had the focus. The window
/// captures them, closes the flyouts that would outlive their fields, rebuilds in the new words, and replays them here.
/// </summary>
internal sealed class LanguageSwitch
{
    private readonly TopLevel _window;

    private readonly Func<IReadOnlyDictionary<string, ISettingsPage>> _pages;

    private readonly QuietUpdate _quiet;

    /// <param name="pages">The pages the window has built now, by section.</param>
    /// <param name="quiet">The window's quiet update, set while the raw text goes back into the rebuilt editors.</param>
    internal LanguageSwitch( TopLevel window, Func<IReadOnlyDictionary<string, ISettingsPage>> pages, QuietUpdate quiet )
    {
        _window = window;
        _pages = pages;
        _quiet = quiet;
    }

    /// <summary>The raw text of each named editor whose name is its own, and each page's own drafts by its section.</summary>
    internal sealed record Drafts( Dictionary<string, string?> Texts, Dictionary<string, object> Pages )
    {
        /// <summary>Nothing to carry, as a reload, a discard or the first load carries nothing.</summary>
        internal static Drafts None => new( [], [] );
    }

    private IEnumerable<GeneratedSettingsPage> Generated => _pages( ).Values.Select( page => page.Rows ).OfType<GeneratedSettingsPage>( );

    /// <summary>The drafts of the pages built now, to replay into those built in the new words.</summary>
    internal Drafts Capture( ) => new( CaptureTextDrafts( ), CapturePageDrafts( ) );

    /// <summary>Gives each rebuilt page the drafts of the page it replaces, then puts the raw text back into the editors of the same name.</summary>
    internal void Replay( Drafts drafts )
    {
        var pages = _pages( );
        foreach ( var (section, state) in drafts.Pages )
        {
            pages.GetValueOrDefault( section )?.RestoreDrafts( state );
        }

        _quiet.Run( ( ) => RestoreEditors( drafts.Texts ) );
    }

    /// <summary>Closes the font and colour flyouts the pages have open, which would outlive the fields the rebuild retires.</summary>
    internal void CloseFlyouts( )
    {
        foreach ( var font in Generated.SelectMany( page => page.FieldViews ).OfType<FontField>( ) )
        {
            font.Popup.Hide( );
        }

        foreach ( var color in PageColors( ).Where( color => color.Popup.IsOpen ) )
        {
            color.Close( );
        }
    }

    /// <summary>
    /// The name of the control to focus again after the rebuild: the colour field whose flyout is open, else the setting control that holds
    /// the focus or the number box around it, else the focused control itself; none when nothing has the focus.
    /// </summary>
    internal string? FocusIdentity( )
    {
        if ( _window.FocusManager?.GetFocusedElement( ) is not Control focused )
        {
            return null;
        }

        var popupOwner = PageColors( ).FirstOrDefault( color => color.Popup.IsOpen );
        if ( popupOwner is not null )
        {
            return popupOwner.Name;
        }

        var owner = focused
            .GetSelfAndVisualAncestors( )
            .OfType<Control>( )
            .FirstOrDefault( control => control is NumericUpDown || IsField( control ) );

        return (owner ?? focused).Name;
    }

    internal void RestoreFocus( string? name, bool tryName, Action fallback )
    {
        var restored = tryName ? TryFocusNamedControl( name ) : false;
        if ( !restored )
        {
            fallback( );
        }
    }

    private bool TryFocusNamedControl( string? name )
    {
        var control = _window
            .GetLogicalDescendants( )
            .OfType<Control>( )
            .FirstOrDefault( control => control.Name == name );

        if ( control is null )
        {
            return false;
        }

        return SettingFocus.Focus( control );
    }

    private Dictionary<string, object> CapturePageDrafts( )
    {
        var drafts = new Dictionary<string, object>( StringComparer.Ordinal );
        foreach ( var (section, page) in _pages( ) )
        {
            if ( page.CaptureDrafts( ) is { } state )
            {
                drafts[section] = state;
            }
        }

        return drafts;
    }

    private Dictionary<string, string?> CaptureTextDrafts( ) => PageTextEditors( )
        .Where( editor => editor.Name is not null )
        .GroupBy( editor => editor.Name! )
        .Where( group => group.Count( ) == 1 )
        .ToDictionary( group => group.Key, group => ReadDraftText( group.Single( ) ) );

    /// <summary>
    /// The setting editors whose text can hold a raw draft the configuration never took: each generated row's text box, editable choice or
    /// number box, the named editors inside a composite field, such as the per-button drag colours, and every page's colour boxes.
    /// </summary>
    private IEnumerable<Control> PageTextEditors( ) => Generated
        .SelectMany( page => page.Fields )
        .Concat( Generated
            .SelectMany( page => page.FieldViews )
            .SelectMany( view => view
                .GetSelfAndLogicalDescendants( )
                .OfType<Control>( ) ) )
        .Concat( PageColors( ).Select( color => color.HexBox ) )
        .Where( control => control is TextBox or NumericUpDown or FontField or ComboBox { IsEditable: true } )
        .Distinct( );

    private static string? ReadDraftText( Control editor ) => editor switch
    {
        TextBox box => box.Text,
        NumericUpDown number => IsNumber( number ) ? null : number.Text,
        ComboBox combo => combo.Text,
        FontField font => font.Value,
        _ => null
    };

    /// <summary>
    /// A number box's text that parses is already its value in the document; only text that does not is a raw draft. A whole-number box
    /// refuses a fraction and a thousands separator, so such text is a raw draft there.
    /// </summary>
    private static bool IsNumber( NumericUpDown number ) =>
        decimal.TryParse( number.Text, System.Globalization.NumberStyles.Number & number.ParsingNumberStyle, number.NumberFormat, out _ );

    private IEnumerable<ColorField> PageColors( ) => _pages( )
        .Values.SelectMany( page => page.View.GetLogicalDescendants( ) )
        .OfType<ColorField>( );

    /// <summary>Whether a control is the main control of a setting of a generated page.</summary>
    private bool IsField( Control control ) => Generated.Any( page => page.Fields.Contains( control ) );

    private void RestoreEditors( Dictionary<string, string?> drafts )
    {
        foreach ( var editor in PageTextEditors( ).ToArray( ) )
        {
            if ( editor.Name is { } name && drafts.TryGetValue( name, out var value ) && ReadDraftText( editor ) != value )
            {
                RestoreTextDraft( editor, value );
            }
        }
    }

    private static void RestoreTextDraft( Control editor, string? value )
    {
        if ( editor is TextBox box )
        {
            box.Text = value;
        }
        else if ( editor is NumericUpDown number )
        {
            number.Text = value;
        }
        else if ( editor is ComboBox combo )
        {
            combo.Text = value;
        }
        else if ( editor is FontField font )
        {
            font.Show( value );
        }
    }
}
