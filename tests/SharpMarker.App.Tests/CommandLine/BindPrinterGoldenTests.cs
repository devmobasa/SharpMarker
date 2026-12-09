using System.Runtime.CompilerServices;
using SharpMarker.App;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App.Tests;

/// <summary>The complete print-binds bytes, pinned before the shared builder moves out of App.</summary>
public sealed class BindPrinterGoldenTests
{
    [Theory]
    [InlineData( "hyprland-lua", true, "lua-cli" )]
    [InlineData( "hyprland-lua", false, "lua-portal" )]
    [InlineData( "hyprland-conf", true, "conf-cli" )]
    [InlineData( "hyprland-conf", false, "conf-portal" )]
    public void OutputStaysByteIdentical( string syntax, bool cli, string fixture )
    {
        using var output = new StringWriter( );
        BindPrinter.Print( syntax, cli, "/opt/sm/wayscriber", null, output, ServiceText.English );
        Assert.Equal( File.ReadAllText( Fixture( fixture ) ), output.ToString( ) );
    }

    private static string Fixture( string name, [CallerFilePath] string source = "" ) =>
        Path.Combine( Path.GetDirectoryName( source )!, $"BindPrinter.{name}.verified.txt" );
}
