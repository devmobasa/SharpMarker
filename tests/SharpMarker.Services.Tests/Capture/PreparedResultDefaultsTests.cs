using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

/// <summary>Default nominal carriers have no case; consumers must keep their explicit defensive null-content policy.</summary>
public sealed class PreparedResultDefaultsTests
{
    [Fact]
    public void AllThreeDefaultPreparationsMatchTheNullContentPattern( )
    {
        PdfPrepared pdf = default;
        SvgPrepared svg = default;
        ExportPrepared png = default;

        Assert.True( pdf is null );
        Assert.True( svg is null );
        Assert.True( png is null );
    }
}
