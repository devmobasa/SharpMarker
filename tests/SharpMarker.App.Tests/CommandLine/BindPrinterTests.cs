using SharpMarker.App;
using SharpMarker.Services;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App.Tests;

/// <summary>
/// <c>--print-binds</c> prints passthrough's bindings, never writes them: the portal forms with the tap-or-hold key first and the guarded
/// chord commented out, the command-line forms with the launcher, and a warning on a compositor build the bindings were not proven on.
/// </summary>
public sealed class BindPrinterTests
{
    [Fact]
    public void TheLuaPortalFormAllowsOnlyTheReleaseOfScrollLockWhileLocked( )
    {
        var text = Print( "hyprland-lua", cli: false, HyprlandEvents.ProvenCommit );

        var template = text.Split( "--[[" )[0];

        Assert.Contains( "local draw_toggle = hl.dsp.global(\"wayscriber:draw-toggle\")", template, StringComparison.Ordinal );
        Assert.Contains( "hl.on(\"input.keyboard.key\", function(_, _, edge) draw_edge = edge end)", template, StringComparison.Ordinal );
        Assert.Contains( "if draw_edge == 1 then hl.dispatch(draw_toggle) end\nend, {ignore_mods=true, transparent=true})", template,
            StringComparison.Ordinal );
        Assert.Contains( "if draw_edge == 0 then hl.dispatch(draw_toggle) end\nend, " +
                         "{locked=true, release=true, ignore_mods=true, transparent=true})", template, StringComparison.Ordinal );
        Assert.Equal( 2, Count( template, "hl.bind(\"Scroll_Lock\"" ) );
        Assert.DoesNotContain( "SUPER + ALT + H\",", template, StringComparison.Ordinal );

        Assert.DoesNotContain( "Warning", text, StringComparison.Ordinal );
        Assert.Contains( "-- Tap to switch drawing on or off. Hold to draw until you release.", text, StringComparison.Ordinal );
        Assert.Contains( "-- hl.bind(\"<key>\", hl.dsp.global(\"wayscriber:draw-hold\"), {locked=true, ignore_mods=true, transparent=true})", text,
            StringComparison.Ordinal );
        Assert.Contains( "re-arms it", text, StringComparison.Ordinal );
    }

    [Fact]
    public void TheGuardedPortalChordAllowsOnlyItsReleaseWhileLocked( )
    {
        var text = Print( "hyprland-lua", cli: false, HyprlandEvents.ProvenCommit );

        Assert.Contains( "    release:set_enabled(true)\nend)\nrelease = hl.bind(\"H\"", text, StringComparison.Ordinal );
        Assert.Contains( "end, {locked=true, release=true, ignore_mods=true, transparent=true})", text, StringComparison.Ordinal );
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
        BindPrinter.Print( "hyprland-lua", true, "/opt/Sharp \"Marker\"/it's]]\\sm", null, output, ServiceText.English );
        var text = output.ToString( );

        Assert.Contains( "hl.dsp.exec_cmd(\"'/opt/Sharp \\\"Marker\\\"/it'\\\\''s\\093\\093\\\\sm' --draw-on\")", text, StringComparison.Ordinal );
        Assert.Equal( 1, Count( text, "]]" ) );
    }

    [Fact]
    public void TheClassicSyntaxHasAnUnlockedHoldOnlyPortalBindAndNoUnprovenCommandLineForm( )
    {
        var portal = Print( "hyprland-conf", cli: false, null );
        var cli = Print( "hyprland-conf", cli: true, null );

        Assert.Contains( "bindit = , Scroll_Lock, global, wayscriber:draw-hold", portal, StringComparison.Ordinal );
        Assert.DoesNotContain( "wayscriber:draw-toggle", portal, StringComparison.Ordinal );
        Assert.DoesNotContain( "exec,", cli, StringComparison.Ordinal );
        Assert.Contains( "--print-binds hyprland-lua --cli", cli, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "hyprland-lua", "-- ", "轻按可开启或关闭绘制。按住可绘制，松开即停止。", "如果 Hyprland 的 Super+Alt+H 绑定没有收到松开操作，下一次按组合键只会重置绑定。再按一次即可绘制。重新加载 Hyprland 配置也可以重置绑定。" )]
    [InlineData( "hyprland-conf", "# ", "按住可绘制，松开即停止。轻按切换绘制需要 Lua 配置。", "没有 Scroll Lock 键时，请使用 Lua 示例中的组合键。" )]
    public void ThePortalBindingPrintsChineseSetupAndRecoveryInstructions( string syntax, string comment, string drawingHelp, string chordHelp )
    {
        using var output = new StringWriter( );

        BindPrinter.Print( syntax, false, "/opt/sm/wayscriber", null, output, new SimplifiedChineseServiceText( ) );

        var text = output.ToString( );

        Assert.Contains( comment + drawingHelp, text, StringComparison.Ordinal );
        Assert.Contains( comment + "需要桌面条目。运行 wayscriber --install-desktop-entry，然后重启后台服务。", text, StringComparison.Ordinal );
        Assert.Contains( comment + chordHelp, text, StringComparison.Ordinal );

        if ( syntax == "hyprland-conf" )
        {
            Assert.Contains( "# 如果在锁屏时松开，Wayscriber 收不到松开操作。解锁后如果仍在绘制，请按 Escape 停止。", text, StringComparison.Ordinal );
        }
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

    [Theory]
    [InlineData( "--portal" )]
    [InlineData( "--portal", "--active" )]
    [InlineData( "--doctor", "--portal" )]
    [InlineData( "--cli", "--active" )]
    public void TheFormOfTheBindingsNeedsPrintBinds( params string[] arguments )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );

        Assert.Equal( "--cli and --portal require --print-binds.", error.Message );
    }

    [Fact]
    public void PortalPrintsTheDefaultForm( )
    {
        var options = LaunchOptions.Parse( ["--print-binds", "hyprland-lua", "--portal"] );

        Assert.Equal( "hyprland-lua", options.PrintBinds );
        Assert.False( options.CliBinds );
    }

    private static string Print( string syntax, bool cli, string? commit )
    {
        using var output = new StringWriter( );
        Assert.Equal( 0, BindPrinter.Print( syntax, cli, "/opt/sm/wayscriber", commit, output, ServiceText.English ) );

        return output.ToString( );
    }

    private static int Count( string text, string value ) => text.Split( value )
                                                                 .Length -
                                                             1;
}
