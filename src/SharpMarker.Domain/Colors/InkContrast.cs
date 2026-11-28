namespace SharpMarker.Domain;

/// <summary>
/// Whether ink reads on a board, by the difference of their OKLab lightness. Lightness contrast is what lets lines and letters be told
/// from what lies beneath, also for eyes that tell hues apart poorly, and OKLab lightness is perceptual, so one threshold serves every hue.
/// </summary>
/// <remarks>
/// The colour is judged as it is, opaque: its alpha and a drawing's opacity are choices to be faint. A difference of
/// <see cref="ReadableDifference"/> is about 2:1 in WCAG contrast for greys. On the whiteboard it flags yellow, lime and near-white ink,
/// on the blackboard black, navy and dark grey, and leaves Wayscriber's red, green, blue, orange and pink alone.
/// </remarks>
public static class InkContrast
{
    /// <summary>The OKLab lightness ink and its board must differ by to read apart.</summary>
    public const double ReadableDifference = 0.2;

    /// <summary>The lightness difference <see cref="Readable"/> moves ink to: clear of the threshold, so 8-bit rounding never brings it back.</summary>
    public const double ReadableTarget = 0.25;

    /// <summary>Boards at least this light take darker ink to read; darker boards take lighter ink.</summary>
    public const double LightBoard = 0.5;

    /// <summary>How far apart in OKLab lightness ink and a board are, the ink judged opaque.</summary>
    public static double LightnessDifference( Rgba ink, Rgba board ) =>
        Math.Abs( Oklab.FromRgba( Opaque( ink ) ).L - Oklab.FromRgba( Opaque( board ) ).L );

    public static bool IsHardToSee( Rgba ink, Rgba board ) => LightnessDifference( ink, board ) < ReadableDifference;

    /// <summary>
    /// Ink that reads on the board, changing only its lightness: darker than a light board or lighter than a dark one, by
    /// <see cref="ReadableTarget"/>. Hue and the chroma asked for stay, and the colour shown gives up chroma only as far as sRGB needs.
    /// Ink that already reads is returned as it is.
    /// </summary>
    public static Oklch Readable( Oklch ink, Rgba board )
    {
        if ( !IsHardToSee( ink.ToRgba( ), board ) )
        {
            return ink;
        }

        var boardLightness = Oklab
            .FromRgba( Opaque( board ) ).L;

        if ( boardLightness >= LightBoard )
        {
            return ink with { Lightness = Math.Max( 0, boardLightness - ReadableTarget ) };
        }

        return ink with { Lightness = Math.Min( 1, boardLightness + ReadableTarget ) };
    }

    private static Rgba Opaque( Rgba color ) => color with { A = byte.MaxValue };
}
