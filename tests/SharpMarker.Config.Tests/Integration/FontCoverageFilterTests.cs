using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class FontCoverageFilterTests
{
    [Fact]
    public void ChineseAndMonospaceCoverageSurviveFamilyDeduplicationAndCombineWithSearch( )
    {
        var catalog = new FontCatalog( [new( "Mixed" ), new( "Mixed", true, true ), new( "Latin", true ), new( "Chinese", Chinese: true )] );
        Assert.Equal( ["Chinese", "Mixed"], catalog.Filter( "", chinese: true ).Select( font => font.Name ) );
        Assert.Equal( ["Mixed"], catalog.Filter( "mix", monospace: true, chinese: true ).Select( font => font.Name ) );
        Assert.Empty( catalog.Filter( "Latin", chinese: true ) );
    }
}
