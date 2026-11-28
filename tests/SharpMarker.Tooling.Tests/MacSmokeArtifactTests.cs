using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling.Tests;

public sealed class MacSmokeArtifactTests
{
    [Theory]
    [InlineData( "export-png", "ink.png" )]
    [InlineData( "export-pdf", "ink.pdf" )]
    [InlineData( "export-svg", "ink.svg" )]
    [InlineData( "replay-gif", "replay.gif" )]
    [InlineData( "session-save", "smoke.wayscriber" )]
    public void SuccessRequiresAnExistingExpectedArtifact( string step, string filename )
    {
        using var folder = new TemporaryDirectory( );
        var item = new MacSmokeEvent( step, "pass", "ok", [filename] );

        Assert.Equal( "fail", MacSmokeArtifacts.Validate( item, folder.Root ).Status );
        File.WriteAllText( Path.Combine( folder.Root, filename ), "not the requested format" );
        Assert.Equal( "fail", MacSmokeArtifacts.Validate( item, folder.Root ).Status );
        Assert.Equal( "fail", MacSmokeArtifacts.Validate( item with { Artifacts = [] }, folder.Root ).Status );
        Assert.Equal( "fail", MacSmokeArtifacts.Validate( item with { Artifacts = ["../outside"] }, folder.Root ).Status );
    }

    [Theory]
    [InlineData( "<svg xmlns='http://www.w3.org/2000/svg'><path d='M0 0 L2 2'/><image href='data:image/png;base64,eA=='/></svg>", "pass" )]
    [InlineData( "<svg xmlns='http://www.w3.org/2000/svg'/>", "fail" )]
    [InlineData( "<html><path/><image/></html>", "fail" )]
    [InlineData( "<svg", "fail" )]
    public void SvgMustParseAndContainDrawingAndImage( string svg, string status )
    {
        using var folder = new TemporaryDirectory( );
        File.WriteAllText( Path.Combine( folder.Root, "ink.svg" ), svg );

        var item = new MacSmokeEvent( "export-svg", "pass", "ok", ["ink.svg"] );
        Assert.Equal( status, MacSmokeArtifacts.Validate( item, folder.Root ).Status );
    }

    [Theory]
    [InlineData( 1, "pass" )]
    [InlineData( 2, "fail" )]
    public void PdfRequiresOneExportedPage( int pages, string status )
    {
        using var folder = new TemporaryDirectory( );
        var pdf = "%PDF-1.4\n" + string.Concat( Enumerable.Repeat( "/Type /Page\n", pages ) ) + "%%EOF";
        File.WriteAllText( Path.Combine( folder.Root, "ink.pdf" ), pdf );

        var item = new MacSmokeEvent( "export-pdf", "pass", "ok", ["ink.pdf"] );
        Assert.Equal( status, MacSmokeArtifacts.Validate( item, folder.Root ).Status );
    }

    [Fact]
    public void SvgRasterFallbackMustDecodeAtTheExportDimensions( )
    {
        using var folder = new TemporaryDirectory( );
        var png = Convert.ToBase64String( MacSmokePngTests.Png( opaque: true ) );
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg'><image href='data:image/png;base64,{png}'/></svg>";
        File.WriteAllText( Path.Combine( folder.Root, "ink.svg" ), svg );
        var item = new MacSmokeEvent( "export-svg", "pass", "ok", ["ink.svg"], Width: 1, Height: 1 );

        Assert.Equal( "pass", MacSmokeArtifacts.Validate( item, folder.Root ).Status );
        Assert.Equal( "fail", MacSmokeArtifacts.Validate( item with { Width = 2 }, folder.Root ).Status );
    }
}
