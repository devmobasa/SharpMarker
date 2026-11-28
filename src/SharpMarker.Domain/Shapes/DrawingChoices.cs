using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>The values used by drawing properties and their English captions. Neither side is parsed from the other.</summary>
public static class DrawingChoices
{
    public static ImmutableArray<PropertyChoice> ArrowStyles { get; } =
    [
        new( Values.Standard, DomainText.Captions.Standard ), new( Values.Pointy, DomainText.Captions.Pointy ), new( Values.Curved, DomainText.Captions.Curved )
    ];

    public static ImmutableArray<PropertyChoice> Heads { get; } =
    [
        new( Values.End, DomainText.Captions.End ), new( Values.Start, DomainText.Captions.Start ), new( Values.Both, DomainText.Captions.Both )
    ];

    public static ImmutableArray<PropertyChoice> RedactionModes { get; } =
    [
        new( Values.Secure, DomainText.Captions.Secure ), new( Values.BlackOut, DomainText.Captions.BlackOut, ControlId: "Black out" ),
        new( Values.Blur, DomainText.Captions.BlurVisualOnly, DomainText.Captions.Blur, "Blur · visual only" ),
        new( Values.Pixelate, DomainText.Captions.PixelateVisualOnly, DomainText.Captions.Pixelate, "Pixelate · visual only" )
    ];

    public static ImmutableArray<PropertyChoice> RedactionAreas { get; } =
    [
        new( Values.Rectangle, DomainText.Captions.Rectangle ), new( Values.Ellipse, DomainText.Captions.Ellipse )
    ];

    public static string ArrowStyleValue( ArrowStyle style ) => style switch
    {
        ArrowStyle.Pointy => Values.Pointy,
        ArrowStyle.Curved => Values.Curved,
        _ => Values.Standard
    };

    public static string HeadsValue( ArrowHeads heads ) => heads switch
    {
        ArrowHeads.Start => Values.Start,
        ArrowHeads.Both => Values.Both,
        _ => Values.End
    };

    public static ArrowStyle? ArrowStyleFromValue( string value ) => value switch
    {
        Values.Standard => ArrowStyle.Standard,
        Values.Pointy => ArrowStyle.Pointy,
        Values.Curved => ArrowStyle.Curved,
        _ => null
    };

    public static ArrowHeads? HeadsFromValue( string value ) => value switch
    {
        Values.End => ArrowHeads.End,
        Values.Start => ArrowHeads.Start,
        Values.Both => ArrowHeads.Both,
        _ => null
    };

    public static string RedactionModeValue( RedactionMode mode ) => mode switch
    {
        RedactionMode.BlackOut => Values.BlackOut,
        RedactionMode.Blur => Values.Blur,
        RedactionMode.Pixelate => Values.Pixelate,
        _ => Values.Secure
    };

    public static string RedactionAreaValue( RedactionAreaKind area ) => area == RedactionAreaKind.Ellipse ? Values.Ellipse : Values.Rectangle;

    public static bool IsVisualOnly( string value ) => value is Values.Blur or Values.Pixelate;

    public static class Values
    {
        public const string Standard = "Standard";

        public const string Pointy = "Pointy";

        public const string Curved = "Curved";

        public const string End = "End";

        public const string Start = "Start";

        public const string Both = "Both";

        public const string Secure = "Secure";

        public const string BlackOut = "BlackOut";

        public const string Blur = "Blur";

        public const string Pixelate = "Pixelate";

        public const string Rectangle = "Rectangle";

        public const string Ellipse = "Ellipse";
    }
}
