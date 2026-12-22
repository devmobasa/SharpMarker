using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// The Settings page structure, built from the companion kit's components: a titled page of cards, each holding rows of a label, a
/// muted description and a control in one column of fixed width at the right.
/// </summary>
internal static class SettingsLayout
{
    /// <summary>Pages stop growing at this width, so labels stay near their controls in a wide window.</summary>
    internal const double PageMaxWidth = 820;

    /// <summary>A page heading keeps at least this much room beside its action before the action moves below it.</summary>
    private const double PageHeadingMinWidth = 240;

    private static TesseraKit Kit => CompanionTheme.Kit;

    /// <summary>Shows or hides a group of choices, and each choice, so a hidden group offers nothing to find or press.</summary>
    internal static void ShowChoices( Panel panel, bool visible )
    {
        panel.IsVisible = visible;
        foreach ( var choice in panel.Children )
        {
            choice.IsVisible = visible;
        }
    }

    /// <summary>A small label that says what the card it is on is used for.</summary>
    internal static Border Chip( string text ) => new( )
    {
        CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius ),
        Padding = new Thickness( CompanionTheme.Unit, CompanionTheme.Unit / 2 ),
        Background = CompanionTheme.Brushes.Selected,
        Child = new TextBlock { Text = text, FontSize = CompanionTheme.Type.Caption.Size, Foreground = CompanionTheme.Brushes.Text }
    };

    /// <param name="action">A control at the heading's end, such as the page's reset; it wraps below the title in a narrow window.</param>
    internal static StackPanel Page( string title, string description, Control? action = null )
    {
        var page = new StackPanel
        {
            Spacing = 2 * CompanionTheme.Unit,
            Margin = new Thickness( 4 * CompanionTheme.Unit, 3.5 * CompanionTheme.Unit, 4 * CompanionTheme.Unit, 4 * CompanionTheme.Unit ),
            MaxWidth = PageMaxWidth
        };

        var heading = new StackPanel { Spacing = Kit.Metrics.Unit, Margin = new Thickness( 0, 0, 0, CompanionTheme.Unit ) };
        var name = Kit.Text( title, Kit.Type.Display );
        name.Name = EditorNames.PageTitle;
        heading.Children.Add( name );

        if ( description.Length > 0 )
        {
            heading.Children.Add( Description( description ) );
        }

        if ( action is null )
        {
            page.Children.Add( heading );

            return page;
        }

        page.Children.Add( new AdaptiveRow( heading, action ) { MinStartWidth = PageHeadingMinWidth, StackedAlignment = HorizontalAlignment.Left } );

        return page;
    }

    /// <summary>The line below a page's title that says what the page is about.</summary>
    internal static TextBlock Description( string text ) => Kit.Text( text, Kit.Type.Body, TextTone.Muted );

    /// <summary>A rounded card whose rows are separated by inset hairlines.</summary>
    internal static Border Card( StackPanel rows ) => Kit.Card( rows );

    /// <summary>
    /// The heading above a card, at the size and colour of the row labels it heads and a heavier weight, so a group reads before its rows
    /// rather than as the quietest text on the page. It keeps the kit's place above the card.
    /// </summary>
    internal static TextBlock CardTitle( string text )
    {
        var title = Kit.Type.BodyStrong.ApplyTo( Kit.CardTitle( text ) );
        title.Foreground = Kit.Brushes.Text;

        return title;
    }

    /// <summary>
    /// One row: the label and its description on the left, and the control in the fixed control column at the right, where every
    /// control ends; switches sit at that edge. When the window is too narrow for both, the control moves below its label.
    /// </summary>
    internal static Border Row( Control labels, Control control ) =>
        Kit.Row( labels, control, control is SegmentedChoice ? SegmentedChoice.ControlWidth : SettingsTheme.ControlWidth );

    /// <summary>The label, with its description below in muted text when there is one.</summary>
    internal static StackPanel Labels( string label, string description ) => Kit.Labels( label, description );

    /// <summary>Draws hairlines between the visible rows only, so filtering never leaves a line at a card's edge.</summary>
    internal static void Separate( StackPanel rows ) => Kit.Separate( rows );

    /// <summary>A small rounded label in a tinted fill, such as a binding's conflict warning, after an optional glyph.</summary>
    internal static Border Badge( string text, IBrush foreground, IBrush fill, Control? glyph = null )
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Kit.Metrics.Unit };
        if ( glyph is not null )
        {
            glyph.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add( glyph );
        }

        var caption = Kit.Type.Overline.ApplyTo( new TextBlock { Text = text, Foreground = foreground, VerticalAlignment = VerticalAlignment.Center } );
        content.Children.Add( caption );

        return new Border
        {
            Background = fill,
            CornerRadius = new CornerRadius( Kit.Metrics.SmallRadius ),
            Padding = new Thickness( Kit.Metrics.Space( 1.5 ), 1 ),
            VerticalAlignment = VerticalAlignment.Center,
            Child = content
        };
    }

    /// <summary>A muted note below a card.</summary>
    internal static TextBlock Note( string text )
    {
        var note = Kit.Text( text, Kit.Type.Description, TextTone.Muted );
        note.Margin = new Thickness( 2, 0, 0, 0 );

        return note;
    }

    /// <summary>Names <paramref name="control"/> for assistive technology by the label beside it.</summary>
    internal static T Labelled<T>( T control, string label ) where T : Control
    {
        if ( control is ColorField color )
        {
            color.Describe( label );
        }
        else
        {
            AutomationProperties.SetName( control, label );
        }

        return control;
    }
}
