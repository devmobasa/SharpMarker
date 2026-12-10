using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PreviewBuildTests
{
    [Theory]
    [InlineData( "--version" )]
    [InlineData( "-V" )]
    public void BothVersionOptionsPrintTheBuildWithoutStartingTheHost( string option )
    {
        using var output = new StringWriter( );

        var handled = PreviewBuild.TryWriteVersion( [option], output );

        Assert.True( handled );
        Assert.Equal( BuildInfo.Parse( PreviewBuild.Version ).Version, output.ToString( ).TrimEnd( ) );
    }

    [Theory]
    [InlineData( "-v" )]
    [InlineData( "--help" )]
    public void OtherOptionsDoNotPrintAVersion( string option )
    {
        using var output = new StringWriter( );

        var handled = PreviewBuild.TryWriteVersion( [option], output );

        Assert.False( handled );
        Assert.Empty( output.ToString( ) );
    }
}
