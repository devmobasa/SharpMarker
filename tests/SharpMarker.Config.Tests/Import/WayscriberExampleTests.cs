using System.Runtime.CompilerServices;

namespace SharpMarker.Config.Tests;

public sealed class WayscriberExampleTests
{
    [Fact]
    public void RealExampleMapsEverySupportedValueWithoutInvalidEntries( )
    {
        var result = WayscriberSettings.Read( File.ReadAllText( Fixture( ) ), new AppConfig( ) );

        Assert.Empty( result.Entries.Where( entry => entry.Disposition == ImportDisposition.Invalid ) );
        var unknown = result.Entries.Where( entry => entry.Disposition == ImportDisposition.Unknown ).ToArray( );
        Assert.True( unknown.Length == 0, string.Join( "\n", unknown.Select( entry => entry.Source ) ) );
        Assert.True( result.Entries.Count( entry => entry.Disposition == ImportDisposition.Mapped ) > 200 );
        Assert.Equal( 3, result.Config.Drawing.DefaultThickness );
        Assert.Equal( "red", result.Config.Drawing.DefaultColor );
        Assert.Equal( 45, result.Config.Session.AutosaveSeconds );
        Assert.Equal( DefaultEraserMode.Pixel, result.Config.Drawing.EraserMode );
        Assert.Equal( "overlay", result.Config.Boards.Start );
        Assert.Equal( 700, result.Config.Drawing.FontWeight );
    }

    [Fact]
    public void NormalizedColorsAndDisabledAutosaveAndArrowHeadsKeepTheirMeaning( )
    {
        const string source = """
                              [session]
                              autosave_enabled = false
                              autosave_interval_ms = 45000
                              [arrow]
                              style = 'double'
                              [laser]
                              color = [1.0, 0.0, 0.0, 1.0]
                              """;
        var result = WayscriberSettings.Read( source, new( ) );

        Assert.Equal( 0, result.Config.Session.AutosaveSeconds );
        Assert.True( result.Config.Session.Save );
        Assert.Equal( DefaultArrowHeads.Both, result.Config.Drawing.ArrowHeads );
        Assert.Equal( DefaultArrowStyle.Standard, result.Config.Drawing.ArrowStyle );
        Assert.Equal( "#ff0000ff", result.Config.Overlay.LaserColor );
        Assert.All( result.Entries.Where( entry => entry.Target == "session.autosaveSeconds" ), entry => Assert.Equal( "0", entry.Value ) );
        Assert.Empty( result.Entries.Where( entry => entry.Disposition == ImportDisposition.Invalid ) );
    }

    private static string Fixture( [CallerFilePath] string source = "" ) => Path.Combine( Path.GetDirectoryName( source )!, "Fixtures", "config.toml" );
}
