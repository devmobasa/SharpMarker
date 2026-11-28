using System.Collections.Immutable;

namespace SharpMarker.Domain.Kinds;

/// <summary>One named note background.</summary>
public sealed record NoteColor( string Key, string Name, Rgba Color );

/// <summary>
/// A sticky note is an ordinary text shape: a note background, dark ink and a wrap width.
/// It adds no shape kind, tool value or session field, so a session file stores it unchanged.
/// </summary>
public static class StickyNotes
{
    public const float DefaultWrapWidth = 220;

    public static ImmutableArray<NoteColor> Colors { get; } =
    [
        new( PropertyNames.Yellow, DomainText.ColorCaptions.Yellow, new Rgba( 255, 240, 140 ) ),
        new( PropertyNames.Orange, DomainText.ColorCaptions.Orange, new Rgba( 255, 214, 165 ) ),
        new( LocalNames.Pink, DomainText.ColorCaptions.Pink, new Rgba( 255, 200, 218 ) ),
        new( PropertyNames.Purple, DomainText.ColorCaptions.Purple, new Rgba( 222, 208, 255 ) ),
        new( PropertyNames.Blue, DomainText.ColorCaptions.Blue, new Rgba( 196, 226, 255 ) ),
        new( PropertyNames.Green, DomainText.ColorCaptions.Green, new Rgba( 200, 238, 190 ) )
    ];

    public static Rgba DefaultColor => Colors[0].Color;

    public static Rgba Ink { get; } = new( 32, 33, 36 );

    /// <summary>220 logical pixels at the default 20 px text size; larger text keeps about the same number of words per line.</summary>
    public static float WrapWidth( float textSize ) => MathF.Max( DefaultWrapWidth, textSize * 11 );

    /// <summary>Wrapped text on a background is a note; text with a background alone stays plain text.</summary>
    public static bool IsNote( TextShape shape ) => shape.TextStyle.Background is not null && shape.WrapWidth is not null;

    public static NoteColor? Find( string key ) => Colors.FirstOrDefault( color => color.Key == key );

    /// <summary>An empty note at the local origin, using the Text tool's font and size with readable ink.</summary>
    public static TextShape Create( ToolSettings tools, Rgba background ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = tools.StyleFor( Tool.Text ) with { Stroke = Ink, Opacity = 1 },
        Text = "",
        TextStyle = tools.Text with { Halo = false, Background = background },
        WrapWidth = WrapWidth( tools.Text.Size )
    };
}

/// <summary>
/// The card behind text with a background. Bounds, hit tests, caret transforms and the painter share it, so the selection
/// frame and the painted card always agree.
/// </summary>
public static class TextBackdrop
{
    /// <summary>Wrapped text with a background is a note: its card is never shorter than three lines.</summary>
    public const int NoteMinimumLines = 3;

    public static float Padding( TextStyle style ) => MathF.Max( 6, style.Size * 0.5f );

    public static float CornerRadius( TextStyle style ) => MathF.Max( 4, style.Size * 0.3f );

    /// <summary>The local frame: the layout box for plain text, otherwise the padded card around it.</summary>
    public static Rect2 Frame( TextLayout layout, TextStyle style, float? wrapWidth )
    {
        var height = layout.Size.Height;
        if ( style.Background is null )
        {
            return new( 0, 0, layout.Size.Width, height );
        }

        if ( wrapWidth is not null )
        {
            var line = layout.Lines.IsEmpty || layout.Lines[0].Height <= 0 ? style.Size : layout.Lines[0].Height;
            height = MathF.Max( height, NoteMinimumLines * line );
        }

        var padding = Padding( style );

        return new( -padding, -padding, layout.Size.Width + padding, height + padding );
    }

    /// <summary>The wrap width that gives a padded card the requested outer width.</summary>
    public static float WrapForWidth( TextStyle style, float width ) =>
        style.Background is null ? width : width - 2 * Padding( style );
}

file static class LocalNames
{
    internal const string Pink = "pink";
}
