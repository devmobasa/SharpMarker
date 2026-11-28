using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Tessera;

/// <summary>Which of the kit's text colours a text block uses.</summary>
public enum TextTone
{
    Base,
    Muted,
    Faint,
    Accent
}

public sealed partial class TesseraKit
{
    /// <summary>A text block in <paramref name="role"/> and <paramref name="tone"/>, wrapping at its width.</summary>
    public TextBlock Text( string text, TextRole role, TextTone tone = TextTone.Base )
    {
        var block = new TextBlock { Text = text, Foreground = Tone( tone ), TextWrapping = TextWrapping.Wrap };

        return role.ApplyTo( block );
    }

    /// <summary>The brush of <paramref name="tone"/>.</summary>
    public IBrush Tone( TextTone tone ) => tone switch
    {
        TextTone.Muted => Brushes.TextMuted,
        TextTone.Faint => Brushes.TextFaint,
        TextTone.Accent => Brushes.TextAccent,
        _ => Brushes.Text
    };

    /// <summary>A page's title with the line below it that says what the page is for, when there is one.</summary>
    public StackPanel PageHeading( string title, string description = "" )
    {
        var heading = new StackPanel { Spacing = Metrics.Unit };
        heading.Children.Add( Text( title, Type.Display ) );
        if ( description.Length > 0 )
        {
            heading.Children.Add( Text( description, Type.Body, TextTone.Muted ) );
        }

        return heading;
    }

    /// <summary>A rounded card on the surface colour with a hairline edge.</summary>
    public Border Card( Control child ) => new( )
    {
        Background = Brushes.Surface,
        BorderBrush = Brushes.Border,
        BorderThickness = new Thickness( Metrics.BorderWidth ),
        CornerRadius = new CornerRadius( Metrics.CardRadius ),
        Child = child
    };

    /// <summary>A small heading above a card, in the overline role.</summary>
    public TextBlock CardTitle( string text )
    {
        var title = Text( text, Type.Overline, TextTone.Muted );
        title.Margin = new Thickness( Metrics.Unit / 2, Metrics.Space( 2 ), 0, -Metrics.Unit );

        return title;
    }

    /// <summary>A label, with its description below in the muted description role when there is one.</summary>
    public StackPanel Labels( string label, string description = "" )
    {
        var labels = new StackPanel { Spacing = Metrics.Unit / 2 };
        labels.Children.Add( Text( label, Type.Body ) );
        if ( description.Length > 0 )
        {
            labels.Children.Add( Text( description, Type.Description, TextTone.Muted ) );
        }

        return labels;
    }

    /// <summary>
    /// One row of a card: <paramref name="labels"/> at the start and <paramref name="control"/> in an end column of
    /// <paramref name="endWidth"/> (the control's own width when unset), moving below the labels in a narrow card. Rows of one card
    /// are divided by <see cref="Separate"/>.
    /// </summary>
    public Border Row( Control labels, Control control, double endWidth = double.NaN ) => new( )
    {
        Padding = new Thickness( Metrics.Space( 4 ), Metrics.Space( 2.5 ) ),
        BorderBrush = Brushes.BorderMuted,
        MinHeight = Metrics.Space( 12 ),
        Child = new AdaptiveRow( labels, control ) { EndWidth = endWidth, MinStartWidth = Metrics.Space( 50 ) }
    };

    /// <summary>Draws hairlines between the visible rows only, so hiding a row never leaves a line at a card's edge.</summary>
    public void Separate( Panel rows )
    {
        ArgumentNullException.ThrowIfNull( rows );

        var first = true;
        foreach ( var row in rows.Children.OfType<Border>( ) )
        {
            if ( !row.IsVisible )
            {
                continue;
            }

            row.BorderThickness = new Thickness( 0, first ? 0 : Metrics.BorderWidth, 0, 0 );
            first = false;
        }
    }

    /// <summary>A small rounded label in a status role's tinted fill, after an optional glyph.</summary>
    public Border Badge( string text, StatusRole status, Control? glyph = null )
    {
        var brushes = Brushes.Of( status );
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Metrics.Unit };
        if ( glyph is not null )
        {
            glyph.VerticalAlignment = VerticalAlignment.Center;
            content.Children.Add( glyph );
        }

        var caption = Type.Overline.ApplyTo( new TextBlock { Text = text, Foreground = brushes.Foreground, VerticalAlignment = VerticalAlignment.Center } );
        content.Children.Add( caption );

        return new Border
        {
            Background = brushes.Fill,
            BorderBrush = brushes.Border,
            BorderThickness = new Thickness( Metrics.BorderWidth ),
            CornerRadius = new CornerRadius( Metrics.SmallRadius ),
            Padding = new Thickness( Metrics.Space( 1.5 ), 0 ),
            VerticalAlignment = VerticalAlignment.Center,
            Child = content
        };
    }

    /// <summary>
    /// The sunken track a row of <see cref="Segment"/> toggle buttons sits in, as <see cref="SegmentedControl"/> draws it. Use it when
    /// an application manages the segments itself.
    /// </summary>
    public Border SegmentTrack( Control segments )
    {
        var track = new Border { Child = segments };
        StyleSegmentTrack( track );

        return track;
    }

    /// <summary>Gives <paramref name="track"/> the segment track's fill, edge, corners and inset.</summary>
    internal void StyleSegmentTrack( Border track )
    {
        track.Background = Brushes.Input;
        track.BorderBrush = Brushes.Border;
        track.BorderThickness = new Thickness( Metrics.BorderWidth );
        track.CornerRadius = new CornerRadius( Metrics.ControlRadius );
        track.Padding = new Thickness( SegmentInset - Metrics.BorderWidth );
    }

    /// <summary>A key of a shortcut, as a raised cap with its name.</summary>
    public Border Keycap( string key ) => new( )
    {
        Background = Brushes.Raised,
        BorderBrush = Brushes.BorderStrong,
        BorderThickness = new Thickness( Metrics.BorderWidth, Metrics.BorderWidth, Metrics.BorderWidth, 2 * Metrics.BorderWidth ),
        CornerRadius = new CornerRadius( Metrics.SmallRadius ),
        MinWidth = Metrics.CompactHeight - Metrics.Unit,
        Padding = new Thickness( Metrics.Space( 1.5 ), 0 ),
        Child = Type.Description.ApplyTo( new TextBlock
        {
            Text = key,
            Foreground = Brushes.Text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        } )
    };
}
