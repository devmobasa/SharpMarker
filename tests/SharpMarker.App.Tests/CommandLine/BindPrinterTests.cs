using SharpMarker.App;
using SharpMarker.Services;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App.Tests;

/// <summary>
/// <c>--print-binds</c> prints passthrough's bindings, never writes them: the portal forms with the dedicated hold key first and the guarded
/// chord commented out, the command-line forms with the launcher, and a warning on a compositor build the bindings were not proven on.
/// </summary>
public sealed class BindPrinterTests
{
    [Fact]
    public void ThePortalFormsBindTheDedicatedKeyAndKeepTheChordCommentedOut( )
    {
        var text = Print( "hyprland-lua", cli: false, HyprlandEvents.ProvenCommit );

        var hold = text.IndexOf( "hl.bind(\"Scroll_Lock\", hl.dsp.global(\"wayscriber:draw-hold\"), {locked=true, ignore_mods=true, transparent=true})",
            StringComparison.Ordinal );

        Assert.True( hold > 0 );
        Assert.True( text.IndexOf( "--[[", StringComparison.Ordinal ) > hold );
        Assert.Equal( 1, Count( text
            .Split( "--[[" )[0], "wayscriber:draw-hold" ) );

        Assert.DoesNotContain( "Warning", text, StringComparison.Ordinal );
        Assert.Contains( "re-arms it", text, StringComparison.Ordinal );
    }

    [Fact]
    public void TheCommandLineFormsRunTheLauncherOnPressAndRelease( )
    {
        var text = Print( "hyprland-lua", cli: true, null );

        Assert.Contains( "hl.dsp.exec_cmd(\"/opt/sm/wayscriber --draw-on\"), {locked=true, ignore_mods=true})", text, StringComparison.Ordinal );
        Assert.Contains( "hl.dsp.exec_cmd(\"/opt/sm/wayscriber --draw-off\"), {locked=true, release=true, ignore_mods=true, transparent=true})", text,
            StringComparison.Ordinal );

        Assert.Contains( "best effort", text, StringComparison.Ordinal );
    }

    [Fact]
    public void ALauncherPathWithSpacesOrQuotesStaysOneShellWordInAValidLuaString( )
    {
        using var output = new StringWriter( );
        BindPrinter.Print( "hyprland-lua", true, "/opt/Sharp \"Marker\"/it's]]\\sm", null, output );
        var text = output.ToString( );

        Assert.Contains( "hl.dsp.exec_cmd(\"'/opt/Sharp \\\"Marker\\\"/it'\\\\''s\\093\\093\\\\sm' --draw-on\")", text, StringComparison.Ordinal );
        Assert.Equal( 1, Count( text, "]]" ) );
    }

    [Fact]
    public void TheClassicSyntaxHasThePortalFormsAndNoUnprovenCommandLineForm( )
    {
        Assert.Contains( "bindlit = , Scroll_Lock, global, wayscriber:draw-hold", Print( "hyprland-conf", cli: false, null ), StringComparison.Ordinal );
        var cli = Print( "hyprland-conf", cli: true, null );
        Assert.DoesNotContain( "exec,", cli, StringComparison.Ordinal );
        Assert.Contains( "--print-binds hyprland-lua --cli", cli, StringComparison.Ordinal );
    }

    [Fact]
    public void AnotherCompositorBuildGetsAWarning( )
    {
        var text = Print( "hyprland-lua", cli: false, "0123456789abcdef" );

        Assert.Contains( "-- Warning: proven on Hyprland 0.56.2 (efb5099); this compositor is 0123456.", text, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "--light-toggle", DaemonControl.TogglePassthrough )]
    [InlineData( "--light-draw-on", DaemonControl.DrawOn )]
    [InlineData( "--light-draw-off", DaemonControl.DrawOff )]
    [InlineData( "--light-draw-toggle", DaemonControl.DrawToggle )]
    public void WayscribersNamesAreTheSameRequests( string flag, DaemonControl control ) =>
        Assert.Equal( control, LaunchOptions.Parse( [flag] )
            .Control );

    [Fact]
    public void PrintBindsTakesASyntaxAndNothingElse( )
    {
        Assert.Equal( "hyprland-conf", LaunchOptions.Parse( ["--print-binds", "hyprland-conf"] )
            .PrintBinds );

        Assert.True( LaunchOptions.Parse( ["--print-binds", "hyprland-lua", "--cli"] )
            .CliBinds );

        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--print-binds", "sway"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--cli"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--print-binds", "hyprland-lua", "--active"] ) );
    }

    private static string Print( string syntax, bool cli, string? commit )
    {
        using var output = new StringWriter( );
        Assert.Equal( 0, BindPrinter.Print( syntax, cli, "/opt/sm/wayscriber", commit, output ) );

        return output.ToString( );
    }

    private static int Count( string text, string value ) => text.Split( value )
                                                                 .Length -
                                                             1;
}
