using System.Globalization;

namespace SharpMarker.Config;

/// <summary>Wayscriber draw/font.rs uses Pango points and weights; native settings and saved text share these conversions.</summary>
public static class WayscriberTypography
{
    public const float PixelsPerPoint = 96f / 72;

    private const int NumericWeightStep = 100;

    private const int NumericWeightRounding = NumericWeightStep / 2;

    public static int? FontWeight( string source )
    {
        var token = source
            .Trim( )
            .ToLowerInvariant( );

        return token switch
        {
            "thin" => 100,
            "ultralight" => 200,
            "light" => 300,
            "semilight" => 350,
            "book" => 380,
            "normal" => 400,
            "medium" => 500,
            "semibold" => 600,
            "bold" => 700,
            "ultrabold" => 800,
            "heavy" or "ultraheavy" => 900,
            _ => NumericWeight( token )
        };
    }

    public static bool IsConfigurationWeight( string source )
    {
        var token = source.ToLowerInvariant( );

        return token is "normal" or "bold" or "light" or "ultralight" or "heavy" or "ultrabold" ||
               uint.TryParse( token, NumberStyles.None, CultureInfo.InvariantCulture, out var weight ) &&
               weight is >= DrawingDefaultLimits.MinimumFontWeight and <= DrawingDefaultLimits.MaximumFontWeight;
    }

    private static int? NumericWeight( string token )
    {
        if ( !uint.TryParse( token, NumberStyles.None, CultureInfo.InvariantCulture, out var weight ) )
        {
            return null;
        }

        var clamped = Math.Clamp( weight, DrawingDefaultLimits.MinimumFontWeight, DrawingDefaultLimits.MaximumFontWeight );

        return ( int ) ((clamped + NumericWeightRounding) / NumericWeightStep * NumericWeightStep);
    }
}
