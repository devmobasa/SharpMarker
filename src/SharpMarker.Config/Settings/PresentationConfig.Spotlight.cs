namespace SharpMarker.Config;

public sealed partial record PresentationConfig
{
    /// <summary>The pointer spotlight's starting magnification; adjustments while presenting last for this run.</summary>
    public float SpotlightMagnification { get; init; } = SpotlightValues.MinimumMagnification;

    public float SpotlightDimOpacity { get; init; } = SpotlightValues.DefaultDimOpacity;

    public float SpotlightFeather { get; init; } = SpotlightValues.DefaultFeather;
}

/// <summary>Shared settings and control limits for the pointer spotlight.</summary>
public static class SpotlightValues
{
    public const float MinimumMagnification = 1;

    public const float MaximumMagnification = 4;

    public const float MagnificationStep = 0.25f;

    public const float MinimumDimOpacity = 0.1f;

    public const float MaximumDimOpacity = 0.95f;

    public const float DefaultDimOpacity = 160 / 255f;

    public const float MinimumFeather = 0;

    public const float MaximumFeather = 0.9f;

    public const float DefaultFeather = 0;

    public const float RadiusPixels = 180;

    public static float NormalizeMagnification( float value ) =>
        ConfigValues.Clamp( value, MinimumMagnification, MaximumMagnification, MinimumMagnification );

    public static float StepMagnification( float value, float steps ) =>
        NormalizeMagnification( NormalizeMagnification( value ) + steps * MagnificationStep );
}
