using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Config and Domain may not reference each other, so a few limits are written in both, and Domain parses the colours Config validates.
/// Interaction reads Config's settings into Domain values, so these cases keep each pair in step where the two meet.
/// </summary>
public sealed class ConfigDomainAgreementTests
{
    [Fact]
    public void StampAndPenFeelLimitsAreTheSameInBoth( )
    {
        Assert.Equal( StampLimits.DefaultSize, DrawingDefaultLimits.DefaultStampSize );
        Assert.Equal( StampLimits.MinimumSize, DrawingDefaultLimits.MinimumStampSize );
        Assert.Equal( StampLimits.MaximumSize, DrawingDefaultLimits.MaximumStampSize );
        Assert.Equal( PresetSlots.MaximumSmoothingPasses, DrawingDefaultLimits.MaximumSmoothingPasses );
        Assert.Equal( PresetSlots.MaximumRecognitionSensitivity, DrawingDefaultLimits.MaximumRecognitionSensitivity );
    }

    [Theory]
    [InlineData( "#fff", 255, 255, 255, 255 )]
    [InlineData( " #ABC ", 0xAA, 0xBB, 0xCC, 255 )]
    [InlineData( "#123456", 0x12, 0x34, 0x56, 255 )]
    [InlineData( "#12345678", 0x12, 0x34, 0x56, 0x78 )]
    public void EveryColourASettingKeepsReadsAsTheSameColour( string text, byte red, byte green, byte blue, byte alpha )
    {
        var kept = HexColors.Normalize( text );

        Assert.True( Rgba.TryParseHex( kept, out var color ) );
        Assert.Equal( new Rgba( red, green, blue, alpha ), color );
    }
}
